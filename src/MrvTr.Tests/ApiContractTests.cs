using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// API sözleşmesi: arayüzün (ve v1'in) güvendiği yanıt alanları. Kod servis katmanına taşınırken ya da yanıt tipleri
/// değişirken bir alanın adı kayarsa ya da düşerse bu testler kırılır. Yeni alan eklemek serbesttir; ad değiştirmek /
/// silmek bilinçli bir sözleşme değişikliğidir (arayüz de aynı anda güncellenir).
/// </summary>
public class ApiContractTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private async Task<HttpClient> LoginAsync(string user)
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return client;
    }

    private static HashSet<string> Keys(JsonElement e) => e.EnumerateObject().Select(p => p.Name).ToHashSet();

    private static void AssertKeys(JsonElement e, string[] expected, string what)
    {
        var actual = Keys(e);
        Assert.True(actual.IsSupersetOf(expected),
            $"{what}: sözleşmedeki alanlar eksik: {string.Join(", ", expected.Except(actual))} (gelen: {string.Join(", ", actual)})");
    }

    private static readonly string[] ReportDetailKeys =
    [
        "id", "imo", "shipName", "regime", "company", "verifier", "shipType", "flag", "canDelete", "equipment", "sources",
        "canEditEquipment", "period", "revision", "status", "total", "editable", "stale", "partialFrom", "partialTo", "content",
        "sourceVoyages", "distanceNm", "seaHours", "fuelConsumption", "createdAt", "updatedAt", "availableTriggers",
        "infoRequestOpen", "events",
    ];

    private static readonly string[] ReportEventKeys =
        ["id", "hasSnapshot", "from", "to", "trigger", "stepCode", "revisionAfter", "actorOrgType", "actorOrgName", "rejected", "note", "at"];

    private static readonly string[] ReportListItemKeys =
    [
        "id", "imo", "shipName", "regime", "period", "revision", "status", "total", "updatedAt", "partialFrom", "partialTo",
        "vrStatus", "vrVersion", "docStatus", "docIssueDate", "docExpiryDate",
    ];

    [Fact]
    public async Task Emission_report_responses_keep_their_fields()
    {
        var sirket = await LoginAsync("sirket");
        var created = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9308182", regime = "Mrv", period = 2021 });
        created.EnsureSuccessStatusCode();
        var detail = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement;
        AssertKeys(detail, ReportDetailKeys, "Rapor oluşturma yanıtı");
        AssertKeys(detail.GetProperty("events")[0], ReportEventKeys, "Rapor olayı");
        var id = detail.GetProperty("id").GetString();

        AssertKeys(JsonDocument.Parse(await sirket.GetStringAsync($"/api/emission-reports/{id}")).RootElement, ReportDetailKeys, "Rapor detayı");

        var list = JsonDocument.Parse(await sirket.GetStringAsync("/api/emission-reports")).RootElement;
        AssertKeys(list, ["count", "reports"], "Rapor listesi");
        AssertKeys(list.GetProperty("reports")[0], ReportListItemKeys, "Rapor listesi satırı");

        var transition = await sirket.PostAsJsonAsync($"/api/emission-reports/{id}/transition", new { trigger = "Gonder" });
        transition.EnsureSuccessStatusCode();
        AssertKeys(JsonDocument.Parse(await transition.Content.ReadAsStringAsync()).RootElement, ReportDetailKeys, "Rapor geçişi yanıtı");

        var document = JsonDocument.Parse(await sirket.GetStringAsync($"/api/emission-reports/{id}/document")).RootElement;
        AssertKeys(document, ["capturedAt", "status", "revision", "regime", "period", "total", "partialFrom", "partialTo", "ship",
            "company", "content", "equipment", "sources", "voyages", "annual"], "Rapor belgesi");
    }
}
