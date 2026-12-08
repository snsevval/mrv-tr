using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// Sefer düzeltmesi (rapor Tablo 60 adım 3–4; YG-036, 042, 044): seferin yeni veri sürümü oluşur, yeniden hesap YENİ kayıttır;
/// önceki hesap kayıtları ve girdi anlık görüntüsü silinmez, değişmez, "güncel değil" olur. Toplamlar yalnız güncel kayıtlardan.
/// Gönderilmiş (içeriği kilitli) rapordaki sefer düzeltilmez; taslak rapor "sonradan değişti" uyarısı verir.
/// </summary>
public class VoyageEditTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static object Table4(string year, decimal berthMgo, int? dataVersion = null, string? reason = null) => new
    {
        departurePort = "BRSSZ", arrivalPort = "NLRTM", departureDate = $"{year}-03-01", arrivalDate = $"{year}-03-04",
        distanceNm = 6000, seaHours = 480, etsYear = int.Parse(year), iceClass = false, dataVersion, reason,
        fuels = new[]
        {
            new { fuelKey = "HFO", mass = 520m, category = "non-EU→EU" },
            new { fuelKey = "MDO", mass = 12m, category = "non-EU→EU" },
            new { fuelKey = "MDO", mass = berthMgo, category = "Within port" },
        },
    };

    private async Task<HttpClient> CompanyAsync()
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = "sirket", password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;

    private static async Task<JsonElement> VoyageAsync(HttpClient client, Guid id) =>
        (await Json(await client.GetAsync("/api/fleet/ships/9308182/voyages"))).GetProperty("voyages").EnumerateArray()
            .Single(v => v.GetProperty("id").GetGuid() == id);

    private static decimal Total(JsonElement voyage, string regime) => Math.Round(voyage.GetProperty("records").EnumerateArray()
        .Single(r => r.GetProperty("regime").GetString() == regime).GetProperty("total").GetDecimal(), 2);

    [Fact]
    public async Task Correcting_a_voyage_recalculates_as_a_new_record_and_keeps_the_old_one()
    {
        var client = await CompanyAsync();
        var created = await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages", Table4("2026", 9m));
        created.EnsureSuccessStatusCode();
        var id = (await Json(created)).GetProperty("id").GetGuid();
        var before = await VoyageAsync(client, id);
        Assert.Equal(1, before.GetProperty("dataVersion").GetInt32());
        Assert.Equal(1713.17m, Total(before, "Mrv"));

        // Tablo 60: rıhtımdaki MGO 9 t değil 11 t
        var put = await client.PutAsJsonAsync($"/api/fleet/ships/9308182/voyages/{id}", Table4("2026", 11m, 1, "Rıhtım MGO sayacı yeniden okundu"));
        Assert.True(put.IsSuccessStatusCode, await put.Content.ReadAsStringAsync());
        Assert.Equal(2, (await Json(put)).GetProperty("dataVersion").GetInt32());

        var after = await VoyageAsync(client, id);
        Assert.Equal(2, after.GetProperty("dataVersion").GetInt32());
        Assert.Equal(3, after.GetProperty("records").GetArrayLength());      // listede yalnız güncel hesaplar
        Assert.Equal(1719.68m, Total(after, "Mrv"));                          // rapor: 1.713,17 → 1.719,68
        Assert.Equal(877.74m, Total(after, "Ets"));                           // rapor: 871,23 → 877,74
        Assert.Equal(11m, after.GetProperty("fuels").EnumerateArray().Last().GetProperty("mass").GetDecimal());

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MrvTrDbContext>();
            var records = await db.CalculationRecords.Include(c => c.InputSnapshot).Where(c => c.VoyageId == id).ToListAsync();
            Assert.Equal(6, records.Count);
            var old = records.Where(c => !c.IsCurrent).ToList();
            var current = records.Where(c => c.IsCurrent).ToList();
            Assert.Equal(3, old.Count);
            Assert.All(old, c => Assert.NotNull(c.SupersededAt));
            Assert.All(old, c => Assert.Equal(1, c.VoyageDataVersion));
            Assert.All(current, c => Assert.Equal(2, c.VoyageDataVersion));
            // önceki hesap ve girdisi değişmedi
            Assert.Equal(1713.17m, Math.Round(old.Single(c => c.Regime == MrvTr.Domain.Regime.Mrv).Total, 2));
            Assert.Contains("\"Mass\":9", old[0].InputSnapshot.Payload);
            Assert.NotEqual(old[0].InputSnapshot.Hash, current[0].InputSnapshot.Hash);

            // önceki değerler, gerekçe ve düzelten kullanıcı denetim izinde
            var audit = await db.AuditEntries.Where(a => a.EntityType == "Voyage" && a.EntityId == id.ToString() && a.Action == "Modified").ToListAsync();
            var change = Assert.Single(audit);
            Assert.Contains("Rıhtım MGO sayacı yeniden okundu", JsonDocument.Parse(change.Changes).RootElement.GetProperty("ChangeReason").GetProperty("new").GetString());
            Assert.NotNull(change.UserId);
            var deletedLines = await db.AuditEntries.Where(a => a.EntityType == "FuelEntry" && a.Action == "Deleted").Select(a => a.Changes).ToListAsync();
            Assert.Contains(deletedLines, c => JsonDocument.Parse(c).RootElement.GetProperty("Mass").GetProperty("old") is var m
                && decimal.Parse(m.ToString(), System.Globalization.CultureInfo.InvariantCulture) == 9m);
        }

        // formu eski sürümle açan ikinci kullanıcı düzeltmeyi ezemez
        var stale = await client.PutAsJsonAsync($"/api/fleet/ships/9308182/voyages/{id}", Table4("2026", 10m, 1));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("stale_version", (await Json(stale)).GetProperty("code").GetString());
        Assert.Equal(1719.68m, Total(await VoyageAsync(client, id), "Mrv"));
    }

    [Fact]
    public async Task A_voyage_in_a_submitted_report_is_locked_and_a_draft_report_shows_the_change()
    {
        var client = await CompanyAsync();
        var created = await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages", Table4("2025", 9m));
        created.EnsureSuccessStatusCode();
        var id = (await Json(created)).GetProperty("id").GetGuid();

        var report = await client.PostAsJsonAsync("/api/emission-reports", new { imo = "9308182", regime = "Mrv", period = 2025 });
        Assert.True(report.IsSuccessStatusCode, await report.Content.ReadAsStringAsync());
        var reportId = (await Json(report)).GetProperty("id").GetGuid();

        // taslak rapor: düzeltme yapılır, rapor "sonradan değişti, yeniden hesaplayın" der; yeniden hesapta güncel kayıtlar
        var put = await client.PutAsJsonAsync($"/api/fleet/ships/9308182/voyages/{id}", Table4("2025", 11m, 1));
        Assert.True(put.IsSuccessStatusCode, await put.Content.ReadAsStringAsync());
        var draft = await Json(await client.GetAsync($"/api/emission-reports/{reportId}"));
        Assert.Contains("changed after this report was created", draft.GetProperty("stale").GetString());
        var recalculated = await client.PostAsync($"/api/emission-reports/{reportId}/recalculate", null);
        Assert.True(recalculated.IsSuccessStatusCode, await recalculated.Content.ReadAsStringAsync());
        Assert.Equal(1719.68m, Math.Round((await Json(await client.GetAsync($"/api/emission-reports/{reportId}"))).GetProperty("total").GetDecimal(), 2));

        // gönderilmiş rapor: içerik kilitli, sefer düzeltilmez (düzeltme raporun yeni revizyonuyla)
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MrvTrDbContext>();
            var r = await db.EmissionReports.SingleAsync(x => x.Id == reportId);
            r.Status = EmissionReportStatus.Gonderildi;
            await db.SaveChangesAsync();
        }
        var locked = await client.PutAsJsonAsync($"/api/fleet/ships/9308182/voyages/{id}", Table4("2025", 12m, 2));
        Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
        var error = await Json(locked);
        Assert.Equal("record_locked", error.GetProperty("code").GetString());
        Assert.Equal("This voyage is part of the MRV emission report for 2025, which has been submitted; its content is locked. "
            + "The correction is made in a new revision of the report.", error.GetProperty("message").GetString());
        Assert.Equal(1719.68m, Total(await VoyageAsync(client, id), "Mrv"));

        // seferi kilitli raporun dönemine taşımak da olmaz
        var other = await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages", Table4("2024", 9m));
        var otherId = (await Json(other)).GetProperty("id").GetGuid();
        var moved = await client.PutAsJsonAsync($"/api/fleet/ships/9308182/voyages/{otherId}", Table4("2025", 9m, 1));
        Assert.Equal(HttpStatusCode.Conflict, moved.StatusCode);
    }

    [Fact]
    public async Task Correction_validates_like_a_new_voyage_and_keeps_the_voyage_type()
    {
        var client = await CompanyAsync();
        var created = await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages", Table4("2023", 9m));
        var id = (await Json(created)).GetProperty("id").GetGuid();

        // bilinmeyen liman, kural sürümü olmayan tarih: düzeltme reddedilir, sefer değişmez
        var badPort = await client.PutAsJsonAsync($"/api/fleet/ships/9308182/voyages/{id}", new
        {
            departurePort = "Atlantis", arrivalPort = "NLRTM", departureDate = "2023-03-01", arrivalDate = "2023-03-04", etsYear = 2023, iceClass = false,
            fuels = new[] { new { fuelKey = "HFO", mass = 100m } },
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badPort.StatusCode);
        var noRule = await client.PutAsJsonAsync($"/api/fleet/ships/9308182/voyages/{id}", new
        {
            departurePort = "BRSSZ", arrivalPort = "NLRTM", departureDate = "2017-03-01", arrivalDate = "2017-03-04", etsYear = 0, iceClass = false,
            fuels = new[] { new { fuelKey = "HFO", mass = 100m } },
        });
        Assert.Equal("rule_version_missing", (await Json(noRule)).GetProperty("code").GetString());
        var voyage = await VoyageAsync(client, id);
        Assert.Equal(1, voyage.GetProperty("dataVersion").GetInt32());
        Assert.Equal(3, voyage.GetProperty("records").GetArrayLength());

        // başka şirketin / olmayan sefer
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"/api/fleet/ships/9308182/voyages/{Guid.NewGuid()}", Table4("2023", 9m))).StatusCode);

        // sefer liman kalışına dönüşmez: liman kalışı işareti yok sayılır, rıhtım satırı varış limanına ait kalır
        var put = await client.PutAsJsonAsync($"/api/fleet/ships/9308182/voyages/{id}", new
        {
            departurePort = "BRSSZ", arrivalPort = "NLRTM", departureDate = "2023-03-01", arrivalDate = "2023-03-04", etsYear = 2023, iceClass = false,
            portStay = true, fuels = new[] { new { fuelKey = "HFO", mass = 100m, category = "Within port" } },
        });
        Assert.True(put.IsSuccessStatusCode, await put.Content.ReadAsStringAsync());
        var edited = await VoyageAsync(client, id);
        Assert.Equal("BRSSZ", edited.GetProperty("departurePort").GetString());
    }

    [Fact]
    public async Task A_report_from_the_annual_record_notices_a_corrected_voyage()
    {
        var client = await CompanyAsync();
        var created = await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages", Table4("2022", 9m));
        var id = (await Json(created)).GetProperty("id").GetGuid();
        async Task SaveAnnual() => Assert.True((await client.PostAsJsonAsync("/api/fleet/ships/9308182/annual-emissions", new
        {
            period = 2022, fromDate = "2022-01-01", toDate = "2022-12-31", partial = false, discriminateIce = false,
            sourceIds = new[] { id }, manualRows = Array.Empty<object>(),
        })).IsSuccessStatusCode);
        await SaveAnnual();
        var report = await client.PostAsJsonAsync("/api/emission-reports", new { imo = "9308182", regime = "Mrv", period = 2022, fromAnnual = true });
        Assert.True(report.IsSuccessStatusCode, await report.Content.ReadAsStringAsync());
        var reportId = (await Json(report)).GetProperty("id").GetGuid();
        Assert.Equal(JsonValueKind.Null, (await Json(report)).GetProperty("stale").ValueKind);

        // yıllık kayda alınmış sefer düzeltilince rapor uyarır; yıllık kayıt yeniden doldurulmadan yeniden hesap yapılmaz
        (await client.PutAsJsonAsync($"/api/fleet/ships/9308182/voyages/{id}", Table4("2022", 11m, 1))).EnsureSuccessStatusCode();
        var stale = (await Json(await client.GetAsync($"/api/emission-reports/{reportId}"))).GetProperty("stale").GetString();
        Assert.StartsWith("Voyage or port emissions were added or changed after the annual emissions were saved.", stale);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"/api/emission-reports/{reportId}/recalculate", null)).StatusCode);

        await SaveAnnual();
        var recalculated = await client.PostAsync($"/api/emission-reports/{reportId}/recalculate", null);
        Assert.True(recalculated.IsSuccessStatusCode, await recalculated.Content.ReadAsStringAsync());
        Assert.Equal(1719.68m, Math.Round((await Json(recalculated)).GetProperty("total").GetDecimal(), 2));
    }
}
