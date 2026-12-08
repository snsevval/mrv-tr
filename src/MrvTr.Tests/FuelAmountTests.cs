using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Domain.Emissions;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// Yakıt miktarında "henüz bilinmiyor" ile "ölçülmüş 0" ayrımı. Boş miktar = bilinmiyor: sefer kaydedilir ama hesaplanmaz, eksik
/// görünür ve dönemin raporu gönderilemez; miktar girilince (düzeltme) hesaplanır. 0 = ölçülmüş sıfır: geçerli, hesaba sıfır katkı.
/// </summary>
public class FuelAmountTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private async Task<HttpClient> CompanyAsync()
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = "sirket", password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;

    private static object Voyage(string year, decimal? mdo, int? dataVersion = null) => new
    {
        departurePort = "GRPIR", arrivalPort = "NLRTM", departureDate = $"{year}-05-01", arrivalDate = $"{year}-05-05",
        distanceNm = 2800, seaHours = 100, etsYear = int.Parse(year), iceClass = false, dataVersion,
        fuels = new object[] { new { fuelKey = "HFO", mass = (decimal?)100m }, new { fuelKey = "MDO", mass = mdo } },
    };

    private static async Task<JsonElement> VoyageAsync(HttpClient client, Guid id) =>
        (await Json(await client.GetAsync("/api/fleet/ships/9308182/voyages"))).GetProperty("voyages").EnumerateArray()
            .Single(v => v.GetProperty("id").GetGuid() == id);

    [Fact]
    public async Task An_unknown_amount_is_recorded_but_not_calculated_and_blocks_the_report_until_it_is_entered()
    {
        var client = await CompanyAsync();
        var created = await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages", Voyage("2021", null));
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());
        var body = await Json(created);
        Assert.False(body.GetProperty("complete").GetBoolean());
        Assert.Equal(0, body.GetProperty("records").GetArrayLength());
        var id = body.GetProperty("id").GetGuid();

        var voyage = await VoyageAsync(client, id);
        Assert.False(voyage.GetProperty("complete").GetBoolean());
        Assert.Equal(0, voyage.GetProperty("records").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, voyage.GetProperty("fuels")[1].GetProperty("mass").ValueKind);   // bilinmiyor ≠ 0

        // dönemin raporu: eksik kayıt uyarısı, gönderilemez, yeniden hesaplanamaz
        var report = await client.PostAsJsonAsync("/api/emission-reports", new { imo = "9308182", regime = "Mrv", period = 2021 });
        Assert.True(report.IsSuccessStatusCode, await report.Content.ReadAsStringAsync());
        var reportId = (await Json(report)).GetProperty("id").GetGuid();
        Assert.Equal("1 voyage or port emission record(s) of this period have fuel amounts that are not known yet. "
            + "Enter the amounts (Actions › Edit) before submitting the report.", (await Json(report)).GetProperty("stale").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/emission-reports/{reportId}/transition", new { trigger = "Gonder" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"/api/emission-reports/{reportId}/recalculate", null)).StatusCode);

        // miktar girilince sefer hesaplanır, rapor güncel değerle yeniden hesaplanır
        var put = await client.PutAsJsonAsync($"/api/fleet/ships/9308182/voyages/{id}", Voyage("2021", 5m, 1));
        Assert.True(put.IsSuccessStatusCode, await put.Content.ReadAsStringAsync());
        Assert.True((await Json(put)).GetProperty("complete").GetBoolean());
        var recalculated = await client.PostAsync($"/api/emission-reports/{reportId}/recalculate", null);
        Assert.True(recalculated.IsSuccessStatusCode, await recalculated.Content.ReadAsStringAsync());
        var lines = new[] { new FuelLine("HFO", 100m, "Not applicable", "EU–EU"), new FuelLine("MDO", 5m, "Not applicable", "EU–EU") };
        Assert.Equal(EmissionCalculator.MrvTotalCo2e(lines), (await Json(recalculated)).GetProperty("total").GetDecimal());
        Assert.Equal(JsonValueKind.Null, (await Json(recalculated)).GetProperty("stale").ValueKind);
    }

    [Fact]
    public async Task A_measured_zero_is_a_valid_amount_and_a_negative_one_is_rejected()
    {
        var client = await CompanyAsync();
        var created = await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages", Voyage("2020", 0m));
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());
        var body = await Json(created);
        Assert.True(body.GetProperty("complete").GetBoolean());
        var mrv = body.GetProperty("records").EnumerateArray().Single(r => r.GetProperty("regime").GetString() == "Mrv").GetProperty("total").GetDecimal();
        Assert.Equal(EmissionCalculator.MrvTotalCo2e([new FuelLine("HFO", 100m, "Not applicable", "EU–EU")]), mrv);
        var voyage = await VoyageAsync(client, body.GetProperty("id").GetGuid());
        Assert.Equal(0m, voyage.GetProperty("fuels")[1].GetProperty("mass").GetDecimal());

        var negative = await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages", Voyage("2020", -1m));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, negative.StatusCode);
        Assert.Equal("Fuel amount cannot be negative. Enter 0 if nothing was consumed, or leave it empty if it is not known yet.",
            (await Json(negative)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task The_file_upload_takes_unknown_and_zero_but_not_an_empty_cell()
    {
        var client = await CompanyAsync();
        var csv = "departurePort;arrivalPort;departureDate;arrivalDate;fuelKey;mass\n"
                + "GRPIR;NLRTM;2019-03-01;2019-03-04;HFO;unknown\n"
                + "GRPIR;NLRTM;2019-04-01;2019-04-04;HFO;0\n"
                + "GRPIR;NLRTM;2019-05-01;2019-05-04;HFO;\n";
        var up = await Json(await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages/upload", new { csv, etsYear = 0, iceClass = false }));
        Assert.Equal(2, up.GetProperty("created").GetInt32());
        Assert.Equal(1, up.GetProperty("failed").GetInt32());
        Assert.StartsWith("Line 4: mass — value is empty", up.GetProperty("errors")[0].GetString());

        var voyages = (await Json(await client.GetAsync("/api/fleet/ships/9308182/voyages"))).GetProperty("voyages").EnumerateArray()
            .Where(v => v.GetProperty("departureDate").GetString()!.StartsWith("2019")).ToList();
        var unknown = voyages.Single(v => v.GetProperty("departureDate").GetString() == "2019-03-01");
        Assert.False(unknown.GetProperty("complete").GetBoolean());
        Assert.Equal(0, unknown.GetProperty("records").GetArrayLength());
        var zero = voyages.Single(v => v.GetProperty("departureDate").GetString() == "2019-04-01");
        Assert.True(zero.GetProperty("complete").GetBoolean());
        Assert.All(zero.GetProperty("records").EnumerateArray(), r => Assert.Equal(0m, r.GetProperty("total").GetDecimal()));

        // aynı "bilinmiyor" satırı ikinci kez girmez
        var again = await Json(await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages/upload",
            new { csv = "departurePort;arrivalPort;departureDate;arrivalDate;fuelKey;mass\nGRPIR;NLRTM;2019-03-01;2019-03-04;HFO;bilinmiyor\n", etsYear = 0, iceClass = false }));
        Assert.Equal(0, again.GetProperty("created").GetInt32());
    }
}
