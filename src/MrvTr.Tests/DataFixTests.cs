using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>Birleşik test raporu (2026-12-02) resmî emisyon verisi bulgularının regresyon testleri.</summary>
public class DataFixTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    private static object ManualRow(string category, decimal mass) => new
    {
        fuelKey = "HFO", mass, machine = "Not applicable", category, report = "Fuel Consumption",
        sourceType = "Main engine", sourceName = "ME1", diff = (string?)null,
    };

    private static async Task SaveAnnual(HttpClient c, string imo, int period, params object[] rows)
    {
        var r = await c.PostAsJsonAsync($"/api/fleet/ships/{imo}/annual-emissions", new
        {
            period, fromDate = $"{period}-01-01", toDate = $"{period}-12-31", partial = false, discriminateIce = false,
            sourceIds = Array.Empty<Guid>(), manualRows = rows,
        });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
    }

    private static async Task<decimal> ReportTotal(HttpClient c, string imo, int period)
    {
        var r = await c.PostAsJsonAsync("/api/emission-reports", new { imo, regime = "Mrv", period, fromAnnual = true });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return J(await r.Content.ReadAsStringAsync()).GetProperty("total").GetDecimal();
    }

    /// <summary>H59: "Out of scope" satırı resmî MRV toplamına eklenmez.</summary>
    [Fact]
    public async Task H59_out_of_scope_rows_are_not_added_to_mrv_total()
    {
        var sirket = await LoginAsync("sirket");
        await SaveAnnual(sirket, "9126742", 2019, ManualRow("EU–EU", 10));
        var inScopeOnly = await ReportTotal(sirket, "9126742", 2019);
        Assert.True(inScopeOnly > 0);

        await SaveAnnual(sirket, "9127459", 2019, ManualRow("EU–EU", 10), ManualRow("Out of scope", 100));
        Assert.Equal(inScopeOnly, await ReportTotal(sirket, "9127459", 2019));
    }

    private static object Voyage(string dep, string arr, decimal mass) => new
    {
        departurePort = "TRIST", arrivalPort = "NLRTM", departureDate = dep, arrivalDate = arr,
        distanceNm = 3000, seaHours = 190, etsYear = 2018, iceClass = false,
        fuels = new[] { new { fuelKey = "HFO", mass, category = "EU–EU" } },
    };

    private static async Task<Guid[]> VoyageIds(HttpClient c, string imo, int year) =>
        J(await c.GetStringAsync($"/api/fleet/ships/{imo}/voyages")).GetProperty("voyages").EnumerateArray()
            .Where(v => v.GetProperty("departureDate").GetString()!.StartsWith(year.ToString()))
            .Select(v => v.GetProperty("id").GetGuid()).ToArray();

    /// <summary>B25: rapor oluşturulduktan sonra eklenen sefer fark edilir; rapor gönderilemez, güncel veriden yeniden hesaplanır.</summary>
    [Fact]
    public async Task B25_report_detects_data_added_after_creation_and_blocks_submission_until_recalculated()
    {
        var sirket = await LoginAsync("sirket");
        const string imo = "9126742"; const int year = 2018;
        (await sirket.PostAsJsonAsync($"/api/fleet/ships/{imo}/voyages", Voyage("2018-03-01", "2018-03-04", 10))).EnsureSuccessStatusCode();
        async Task Annual() => Assert.True((await sirket.PostAsJsonAsync($"/api/fleet/ships/{imo}/annual-emissions", new
        {
            period = year, fromDate = "2018-01-01", toDate = "2018-12-31", partial = false, discriminateIce = false,
            sourceIds = await VoyageIds(sirket, imo, year), manualRows = Array.Empty<object>(),
        })).IsSuccessStatusCode);
        await Annual();
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo, regime = "Mrv", period = year, fromAnnual = true });
        Assert.True(create.IsSuccessStatusCode, await create.Content.ReadAsStringAsync());
        var report = J(await create.Content.ReadAsStringAsync());
        var id = report.GetProperty("id").GetString();
        var first = report.GetProperty("total").GetDecimal();
        Assert.Equal(JsonValueKind.Null, report.GetProperty("stale").ValueKind);

        // rapordan sonra ikinci sefer: uyarı, gönderim engeli; yıllık kayıt güncellenmeden yeniden hesaplama da olmaz
        (await sirket.PostAsJsonAsync($"/api/fleet/ships/{imo}/voyages", Voyage("2018-05-01", "2018-05-04", 20))).EnsureSuccessStatusCode();
        Assert.Equal(JsonValueKind.String, J(await sirket.GetStringAsync($"/api/emission-reports/{id}")).GetProperty("stale").ValueKind);
        Assert.Equal(HttpStatusCode.Conflict, (await sirket.PostAsJsonAsync($"/api/emission-reports/{id}/transition", new { trigger = "Gonder" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await sirket.PostAsync($"/api/emission-reports/{id}/recalculate", null)).StatusCode);

        // yıllık kayıt yeniden doldurulunca rapor yeniden hesaplanır ve gönderilebilir
        await Annual();
        var recalc = await sirket.PostAsync($"/api/emission-reports/{id}/recalculate", null);
        Assert.True(recalc.IsSuccessStatusCode, await recalc.Content.ReadAsStringAsync());
        var updated = J(await recalc.Content.ReadAsStringAsync());
        Assert.Equal(first * 3, updated.GetProperty("total").GetDecimal());
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("stale").ValueKind);
        (await sirket.PostAsJsonAsync($"/api/emission-reports/{id}/transition", new { trigger = "Gonder" })).EnsureSuccessStatusCode();
    }

    /// <summary>B2, B8, B9, B10, B13, B5: CSV satırları sessizce dönüştürülmez; geçersiz satır açık hatayla reddedilir, dönem satırın tarihinden gelir.</summary>
    [Fact]
    public async Task Csv_upload_rejects_ambiguous_values_and_uses_row_dates()
    {
        var sirket = await LoginAsync("sirket");
        const string imo = "9127459";
        var csv = string.Join("\n",
            "departurePort;arrivalPort;departureDate;arrivalDate;distanceNm;fuelKey;mass;category;machine",
            "TRIST;NLRTM;20-12-2017;22-12-2017;300;HFO;1,5;EU-EU;",            // geçerli: dd-MM-yyyy, ondalık virgül, ASCII kategori
            "TRIST;NLRTM;01/02/2017;03/02/2017;300;HFO;2.5;EU–EU;",            // geçerli: dd/MM/yyyy = 1 Şubat
            "TRIST;NLRTM;2017-13-40;2017-12-31;300;HFO;2;EU–EU;",             // B8: geçersiz tarih
            "TRIST;NLRTM;;2017-12-31;300;HFO;2;EU–EU;",                        // B8: boş tarih ("bugün" olmamalı)
            "TRIST;NLRTM;2017-03-01;2017-03-02;300;HFO;1.250;EU–EU;",          // B9: belirsiz sayı
            "TRIST;NLRTM;2017-03-01;2017-03-02;300;HFO;2;Foo;",                // B10: bilinmeyen kategori
            "TRIST;NLRTM;2017-03-01;2017-03-02;300;LNG;2;EU–EU;LNG Otto XYZ",  // B10: bilinmeyen makine
            "TRIST;NLRTM;2017-03-05;2017-03-02;300;HFO;2;EU–EU;",              // B13: varış kalkıştan önce
            "TRIST;NLRTM;2017-03-01;2017-03-02;300;HFO;-5;EU–EU;");            // B5: negatif kütle
        var up = await sirket.PostAsJsonAsync($"/api/fleet/ships/{imo}/voyages/upload", new { csv, etsYear = 0, iceClass = false });
        Assert.True(up.IsSuccessStatusCode, await up.Content.ReadAsStringAsync());
        var res = J(await up.Content.ReadAsStringAsync());
        Assert.Equal(2, res.GetProperty("created").GetInt32());
        Assert.Equal(7, res.GetProperty("failed").GetInt32());

        var voyages = J(await sirket.GetStringAsync($"/api/fleet/ships/{imo}/voyages")).GetProperty("voyages").EnumerateArray()
            .Where(v => v.GetProperty("departureDate").GetString()!.StartsWith("2017")).ToList();
        Assert.Equal(new[] { "2017-02-01", "2017-12-20" }, voyages.Select(v => v.GetProperty("departureDate").GetString()).Order().ToArray());
        // B2: dönem bugünün yılı değil seferin yılı
        Assert.All(voyages, v => Assert.All(v.GetProperty("records").EnumerateArray(), r => Assert.Equal(2017, r.GetProperty("period").GetInt32())));
    }

    /// <summary>B5, B13, B2: elle girişte negatif kütle, ters tarih reddedilir; yıl verilmezse dönem seferin yılıdır.</summary>
    [Fact]
    public async Task Interactive_voyage_rejects_negative_mass_and_reversed_dates()
    {
        var sirket = await LoginAsync("sirket");
        const string imo = "9308182";
        object V(string dep, string arr, decimal mass, string category = "EU–EU") => new
        {
            departurePort = "TRIST", arrivalPort = "NLRTM", departureDate = dep, arrivalDate = arr, distanceNm = 300, seaHours = 20,
            etsYear = 0, iceClass = false, fuels = new[] { new { fuelKey = "HFO", mass, category } },
        };
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await sirket.PostAsJsonAsync($"/api/fleet/ships/{imo}/voyages", V("2016-03-01", "2016-03-02", -5))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await sirket.PostAsJsonAsync($"/api/fleet/ships/{imo}/voyages", V("2016-03-05", "2016-03-02", 5))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await sirket.PostAsJsonAsync($"/api/fleet/ships/{imo}/voyages", V("2016-03-01", "2016-03-02", 5, "Foo"))).StatusCode);
        var ok = await sirket.PostAsJsonAsync($"/api/fleet/ships/{imo}/voyages", V("2016-03-01", "2016-03-02", 5));
        Assert.True(ok.StatusCode == HttpStatusCode.Created, await ok.Content.ReadAsStringAsync());
        Assert.All(J(await ok.Content.ReadAsStringAsync()).GetProperty("records").EnumerateArray(), r => Assert.Equal(2016, r.GetProperty("period").GetInt32()));
        // liman: ATA (arrivalDate) ≤ ATD (departureDate); tersi reddedilir
        object P(string ata, string atd) => new
        {
            departurePort = "Rotterdam", arrivalPort = "Rotterdam", departureDate = atd, arrivalDate = ata, etsYear = 0, iceClass = false,
            portActivity = "At berth", portCountry = "NL", fuels = new[] { new { fuelKey = "MDO", mass = 2m, category = "Within port" } },
        };
        var port = await sirket.PostAsJsonAsync($"/api/fleet/ships/{imo}/voyages", P("2016-04-01", "2016-04-03"));
        Assert.True(port.StatusCode == HttpStatusCode.Created, await port.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await sirket.PostAsJsonAsync($"/api/fleet/ships/{imo}/voyages", P("2016-04-03", "2016-04-01"))).StatusCode);
    }

    /// <summary>B6: tanımsız rejimli ya da dönemsiz rapor oluşturulamaz.</summary>
    [Fact]
    public async Task B6_report_with_undefined_regime_or_missing_period_is_rejected()
    {
        var sirket = await LoginAsync("sirket");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = 99, period = 2024 })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv" })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2999 })).StatusCode);
    }

    /// <summary>B1: doğrulama anındaki rapor içeriği saklanır; sonraki revizyonda içerik değişse de doğrulanan sürüm okunabilir.</summary>
    [Fact]
    public async Task B1_verified_content_is_preserved_after_revision()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9308182", regime = "Mrv", period = 2020 });
        Assert.True(create.IsSuccessStatusCode, await create.Content.ReadAsStringAsync());
        var id = J(await create.Content.ReadAsStringAsync()).GetProperty("id").GetString();
        (await sirket.PostAsJsonAsync($"/api/emission-reports/{id}/equipment", new { name = "Flow meter ME", appliedTo = "Fuel line" })).EnsureSuccessStatusCode();
        Task<HttpResponseMessage> Tr(HttpClient c, string t) => c.PostAsJsonAsync($"/api/emission-reports/{id}/transition", new { trigger = t });
        (await Tr(sirket, "Gonder")).EnsureSuccessStatusCode();
        (await Tr(dogrulayici, "Dogrula")).EnsureSuccessStatusCode();
        (await Tr(sirket, "IdareyeSun")).EnsureSuccessStatusCode();
        (await Tr(sirket, "YenidenDuzenle")).EnsureSuccessStatusCode();
        // revizyonda içerik değişir
        (await sirket.PostAsJsonAsync($"/api/emission-reports/{id}/equipment", new { name = "Flow meter AE", appliedTo = "Fuel line" })).EnsureSuccessStatusCode();

        var events = J(await sirket.GetStringAsync($"/api/emission-reports/{id}")).GetProperty("events").EnumerateArray().ToList();
        var verified = events.Single(e => e.GetProperty("trigger").GetString() == "Dogrula" && !e.GetProperty("rejected").GetBoolean());
        Assert.True(verified.GetProperty("hasSnapshot").GetBoolean());
        var snap = J(await sirket.GetStringAsync($"/api/emission-reports/{id}/versions/{verified.GetProperty("id").GetString()}"));
        Assert.Equal("Dogrulandi", snap.GetProperty("status").GetString());
        Assert.Equal(new[] { "Flow meter ME" }, snap.GetProperty("equipment").EnumerateArray().Select(x => x.GetProperty("name").GetString()).ToArray());
        // başka şirket bu içeriği okuyamaz
        Assert.Equal(HttpStatusCode.NotFound, (await (await LoginAsync("digersirket")).GetAsync($"/api/emission-reports/{id}/versions/{verified.GetProperty("id").GetString()}")).StatusCode);
    }

    /// <summary>B4: zorunlu gemi bilgileri eksik gemide izleme planı açılamaz.</summary>
    [Fact]
    public async Task B4_monitoring_plan_requires_mandatory_ship_particulars()
    {
        var sirket = await LoginAsync("sirket");
        (await sirket.PostAsJsonAsync("/api/fleet/ships", new { imo = "9999990", name = "NO TYPE" })).EnsureSuccessStatusCode();
        var r = await sirket.PostAsJsonAsync("/api/monitoring-plans", new { imo = "9999990", regime = "Mrv", title = "x" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        Assert.Contains("Ship type", J(await r.Content.ReadAsStringAsync()).GetProperty("message").GetString());
    }

    /// <summary>H15: demo gemilerinin tipi THETIS listesinden (İngilizce); listede olmayan tip reddedilir.</summary>
    [Fact]
    public async Task H15_ship_types_come_from_the_fixed_list()
    {
        var sirket = await LoginAsync("sirket");
        var ships = J(await sirket.GetStringAsync("/api/ships")).GetProperty("ships").EnumerateArray().ToList();
        Assert.All(ships, s => Assert.Equal("Container ship", s.GetProperty("shipType").GetString()));
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await sirket.PostAsJsonAsync("/api/fleet/ships", new { imo = "9999989", name = "X", shipType = "Konteyner gemisi", flag = "Malta" })).StatusCode);
    }
}
