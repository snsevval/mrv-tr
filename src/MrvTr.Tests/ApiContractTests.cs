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
    public async Task Fleet_responses_keep_their_fields()
    {
        var sirket = await LoginAsync("sirket");
        var fleet = JsonDocument.Parse(await sirket.GetStringAsync("/api/fleet/ships")).RootElement;
        AssertKeys(fleet, ["count", "ships", "formerShips"], "Filom");
        var voyages = JsonDocument.Parse(await sirket.GetStringAsync("/api/fleet/ships/9308182/voyages")).RootElement;
        AssertKeys(voyages, ["count", "voyages"], "Seferler");
        var annual = JsonDocument.Parse(await sirket.GetStringAsync("/api/fleet/ships/9308182/annual-emissions")).RootElement;
        AssertKeys(annual, ["items", "availablePeriods", "previousReports"], "Yıllık emisyonlar");
        var lookup = JsonDocument.Parse(await sirket.GetStringAsync("/api/fleet/ships/lookup/9238064")).RootElement;
        AssertKeys(lookup, ["found"], "Gemi sorgusu");
    }

    [Fact]
    public async Task Monitoring_plan_responses_keep_their_fields()
    {
        var sirket = await LoginAsync("sirket");
        var created = await sirket.PostAsJsonAsync("/api/monitoring-plans", new { imo = "9127459", regime = "Mrv", title = "Sözleşme MP" });
        Assert.Equal(System.Net.HttpStatusCode.Created, created.StatusCode);
        var detail = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement;
        string[] detailKeys = ["id", "imo", "shipName", "regime", "version", "status", "title", "createdAt", "updatedAt", "creationDate",
            "sections", "documentVersions", "equipment", "sources", "canEditEquipment", "companyName", "verifierName", "availableTriggers",
            "terminal", "events"];
        AssertKeys(detail, detailKeys, "Plan detayı");
        AssertKeys(detail.GetProperty("events")[0], ["from", "to", "trigger", "actorOrgType", "actorOrgName", "rejected", "note", "at", "actorUserName"], "Plan olayı");
        var id = detail.GetProperty("id").GetString();
        var section = await sirket.PutAsJsonAsync($"/api/monitoring-plans/{id}/sections/company", new { name = "x" });
        section.EnsureSuccessStatusCode();
        AssertKeys(JsonDocument.Parse(await section.Content.ReadAsStringAsync()).RootElement, detailKeys, "Bölüm kaydetme yanıtı");
        var list = JsonDocument.Parse(await sirket.GetStringAsync("/api/monitoring-plans")).RootElement;
        AssertKeys(list, ["count", "plans"], "Plan listesi");
        AssertKeys(list.GetProperty("plans")[0], ["id", "imo", "shipName", "regime", "version", "status", "title", "updatedAt"], "Plan listesi satırı");
    }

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

        // Yinelenen rapor: 409 + kendi raporunun kimliği (arayüz mevcut rapora yönlendirir)
        var duplicate = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9308182", regime = "Mrv", period = 2021 });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, duplicate.StatusCode);
        var dup = JsonDocument.Parse(await duplicate.Content.ReadAsStringAsync()).RootElement;
        AssertKeys(dup, ["message", "reportId"], "Yinelenen rapor yanıtı");
        Assert.Equal(id, dup.GetProperty("reportId").GetString());

        // Tablolar (taslak raporda): { items, added }
        var draft = JsonDocument.Parse(await (await sirket.PostAsJsonAsync("/api/emission-reports",
            new { imo = "9126742", regime = "Mrv", period = 2021 })).Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString();
        var equipment = await sirket.PostAsJsonAsync($"/api/emission-reports/{draft}/equipment", new { name = "Debimetre", appliedTo = "Tanks" });
        equipment.EnsureSuccessStatusCode();
        var eq = JsonDocument.Parse(await equipment.Content.ReadAsStringAsync()).RootElement;
        AssertKeys(eq, ["items", "added"], "Ekipman tablosu");
        AssertKeys(eq.GetProperty("items")[0], ["id", "name", "appliedTo", "technicalDescription"], "Ekipman satırı");
        var source = await sirket.PostAsJsonAsync($"/api/emission-reports/{draft}/sources", new { identification = "ME", sourceClass = "Main engine" });
        source.EnsureSuccessStatusCode();
        AssertKeys(JsonDocument.Parse(await source.Content.ReadAsStringAsync()).RootElement, ["items", "added"], "Kaynak tablosu");

        // Bulgular ve doğrulama raporu sekmesi
        var finding = await sirket.PostAsJsonAsync($"/api/emission-reports/{draft}/findings",
            new { finding = "Misstatement", status = "Open", description = "Eksik sefer", regulationReference = "Md. 14" });
        finding.EnsureSuccessStatusCode();
        AssertKeys(JsonDocument.Parse(await finding.Content.ReadAsStringAsync()).RootElement,
            ["id", "number", "finding", "regulationReference", "status", "description", "reportedAt", "reportedBy", "editedAt", "editedBy"], "Bulgu");
        AssertKeys(JsonDocument.Parse(await sirket.GetStringAsync($"/api/emission-reports/{draft}/findings")).RootElement, ["findings"], "Bulgu listesi");
        var vr = JsonDocument.Parse(await sirket.GetStringAsync($"/api/emission-reports/{draft}/verification-reports")).RootElement;
        AssertKeys(vr, ["canEdit", "erStatus", "vrStatus", "erReference", "docExpiryDate", "mpReferences", "regime", "signatories", "versions",
            "period", "ship", "company", "verifier"], "Doğrulama raporu sekmesi");
        AssertKeys(vr.GetProperty("ship"), ["imo", "name", "shipType", "flag"], "VR gemi künyesi");
        AssertKeys(vr.GetProperty("company"), ["name", "address", "city", "country", "ppb", "number"], "VR şirket künyesi");

        var document = JsonDocument.Parse(await sirket.GetStringAsync($"/api/emission-reports/{id}/document")).RootElement;
        AssertKeys(document, ["capturedAt", "status", "revision", "regime", "period", "total", "partialFrom", "partialTo", "ship",
            "company", "content", "equipment", "sources", "voyages", "annual"], "Rapor belgesi");
    }
}
