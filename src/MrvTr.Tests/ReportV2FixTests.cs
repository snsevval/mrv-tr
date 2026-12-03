using MrvTr.Domain;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>Birleşik test raporunun ikinci sürümündeki yeni bulgular (E1, Ş4, Ş5, H41 Not Compliant).</summary>
public class ReportV2FixTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    private static Task<HttpResponseMessage> Tr(HttpClient c, string id, string trigger) =>
        c.PostAsJsonAsync($"/api/emission-reports/{id}/transition", new { trigger, note = "Test note" });

    private static async Task<string> PartnershipAsync(HttpClient sirket, HttpClient dogrulayici, string reference)
    {
        var verifierId = J(await dogrulayici.GetStringAsync("/api/auth/me")).GetProperty("organizationId").GetString();
        var pr = await sirket.PostAsJsonAsync("/api/partnerships", new
        {
            companyRef = reference, companyNumber = "1", companyName = "Örnek Denizcilik", companyCountry = "Türkiye",
            verifierNumber = "343", verifierName = "Örnek Doğrulama Kuruluşu", verifierCountry = "Türkiye", accreditation = "x", verifierId,
        });
        pr.EnsureSuccessStatusCode();
        var id = J(await pr.Content.ReadAsStringAsync()).GetProperty("id").GetString()!;
        (await dogrulayici.PostAsync($"/api/partnerships/{id}/accept", null)).EnsureSuccessStatusCode();
        return id;
    }

    /// <summary>E1: doğrulayıcı ortaklığı iptal edince şirketin gemilerindeki atamaları kapanır; gemiler My Fleet'ten düşer.</summary>
    [Fact]
    public async Task E1_revoking_partnership_closes_verifier_assignments()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var partnership = await PartnershipAsync(sirket, dogrulayici, "e1");
        Assert.NotEmpty(J(await dogrulayici.GetStringAsync("/api/ships")).GetProperty("ships").EnumerateArray());

        (await dogrulayici.PostAsync($"/api/partnerships/{partnership}/revoke", null)).EnsureSuccessStatusCode();
        Assert.Empty(J(await dogrulayici.GetStringAsync("/api/ships")).GetProperty("ships").EnumerateArray());
    }

    /// <summary>Ş5: aynı CSV ikinci kez yüklenince seferler tekrar kaydedilmez; satırlar gerekçesiyle atlanır.</summary>
    [Fact]
    public async Task S5_uploading_the_same_csv_twice_does_not_duplicate_voyages()
    {
        var sirket = await LoginAsync("sirket");
        var csv = "departurePort;arrivalPort;departureDate;arrivalDate;distanceNm;fuelKey;mass;category;machine\n"
            + "TRIST;NLRTM;2019-03-01;2019-03-09;3000;HFO;12;EU→non-EU;\n"
            + "TRIST;NLRTM;2019-03-01;2019-03-09;3000;HFO;12;EU→non-EU;\n";   // aynı dosyada da tekrar
        async Task<JsonElement> Upload() => J(await (await sirket.PostAsJsonAsync("/api/fleet/ships/9308182/voyages/upload",
            new { csv, etsYear = 0, iceClass = false })).Content.ReadAsStringAsync());
        var first = await Upload();
        Assert.Equal(1, first.GetProperty("created").GetInt32());
        Assert.Contains("already recorded", first.GetProperty("errors")[0].GetString());
        var second = await Upload();
        Assert.Equal(0, second.GetProperty("created").GetInt32());
        Assert.Equal(2, second.GetProperty("failed").GetInt32());
    }

    /// <summary>Ş4: aynı XML eşzamanlı yüklenince aynı gemi için tek Taslak plan oluşur.</summary>
    [Fact]
    public async Task S4_concurrent_xml_uploads_create_a_single_draft_plan()
    {
        var sirket = await LoginAsync("sirket");
        var xml = """
            <monitoringPlans><monitoringPlan shipImoNumber="9308182">
              <particulars><creationDate>06-12-2025</creationDate></particulars>
              <ship><name>TURKON EGYPT</name><shipType>CONTAINER</shipType><grossTonnage>156020</grossTonnage><flag>MT</flag><ownerName>Owner Ltd</ownerName></ship>
              <company><number>5412542</number><name>Mike Wood Shipping</name></company>
              <measuringEquipment><measuringEquipmentEntry><name>Flow meter</name><appliedToCode>FUEL_LINE</appliedToCode></measuringEquipmentEntry></measuringEquipment>
              <emissionSources><emissionSourceEntry><emissionSourceTypeCode>MAIN_ENGINE</emissionSourceTypeCode><name>Engine #1</name>
                <fuelTypeCode>HFO</fuelTypeCode><monitoringMethodCode>METHOD_A</monitoringMethodCode><measuringEquipmentName>Flow meter</measuringEquipmentName>
                <uncertaintyTypeCode>DEFAULT</uncertaintyTypeCode><uncertainty>2.5</uncertainty></emissionSourceEntry></emissionSources>
              <fuelTypes><fuelTypeEntry><fuelOriginCode>FOSSIL</fuelOriginCode><fuelTypeCode>HFO</fuelTypeCode><referenceCode>DEFAULT</referenceCode></fuelTypeEntry></fuelTypes>
              <procedures><procedureEntry code="CARGO_GAP"><title>Gap</title></procedureEntry></procedures>
            </monitoringPlan></monitoringPlans>
            """;
        var uploads = Enumerable.Range(0, 3).Select(_ => sirket.PostAsJsonAsync("/api/monitoring-plans/xml",
            new { fileName = "mp.xml", content = xml, regime = "Mrv", submit = true }));
        foreach (var r in await Task.WhenAll(uploads))
        {
            r.EnsureSuccessStatusCode();
            Assert.Equal(0, J(await r.Content.ReadAsStringAsync()).GetProperty("errors").GetInt32());
        }
        var plans = J(await sirket.GetStringAsync("/api/monitoring-plans")).GetProperty("plans").EnumerateArray()
            .Where(p => p.GetProperty("imo").GetString() == "9308182" && p.GetProperty("regime").GetString() == "Mrv"
                && p.GetProperty("status").GetString() == "Taslak").ToList();
        Assert.Single(plans);
    }

    /// <summary>H41: Not Compliant kararından sonra listede eski VR "Satisfactory" ve DoC geçerli görünmez.</summary>
    [Fact]
    public async Task H41_not_compliant_hides_previous_satisfactory_vr_and_doc()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2025 });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var id = J(await create.Content.ReadAsStringAsync()).GetProperty("id").GetString()!;
        (await Tr(sirket, id, "Gonder")).EnsureSuccessStatusCode();
        (await Tr(dogrulayici, id, "Dogrula")).EnsureSuccessStatusCode();
        var today = TurkeyTime.Today.ToString("yyyy-MM-dd");
        (await dogrulayici.PostAsJsonAsync($"/api/emission-reports/{id}/verification-reports",
            new { mpNotInThetis = true, vrDate = today, docIssueDate = today })).EnsureSuccessStatusCode();
        JsonElement Row(JsonElement list) => list.GetProperty("reports").EnumerateArray().First(r => r.GetProperty("id").GetString() == id);
        var before = Row(J(await sirket.GetStringAsync("/api/emission-reports")));
        Assert.Equal("Satisfactory", before.GetProperty("vrStatus").GetString());
        Assert.Equal("Valid", before.GetProperty("docStatus").GetString());

        (await Tr(sirket, id, "YenidenDuzenle")).EnsureSuccessStatusCode();
        (await Tr(sirket, id, "Gonder")).EnsureSuccessStatusCode();
        (await Tr(dogrulayici, id, "OlumsuzSonucla")).EnsureSuccessStatusCode();
        var after = Row(J(await sirket.GetStringAsync("/api/emission-reports")));
        Assert.Equal("Unsatisfactory", after.GetProperty("vrStatus").GetString());
        Assert.Equal("Invalid", after.GetProperty("docStatus").GetString());
        Assert.Equal(JsonValueKind.Null, after.GetProperty("docIssueDate").ValueKind);
    }
}

/// <summary>H68 (ayrı veritabanı: ortaklık silinince atamalar kapanır, diğer testleri etkilemesin).</summary>
public class PartnershipNotificationTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    private static async Task<string> PartnershipAsync(HttpClient sirket, HttpClient dogrulayici, string reference)
    {
        var verifierId = J(await dogrulayici.GetStringAsync("/api/auth/me")).GetProperty("organizationId").GetString();
        var pr = await sirket.PostAsJsonAsync("/api/partnerships", new
        {
            companyRef = reference, companyNumber = "1", companyName = "Örnek Denizcilik", companyCountry = "Türkiye",
            verifierNumber = "343", verifierName = "Örnek Doğrulama Kuruluşu", verifierCountry = "Türkiye", accreditation = "x", verifierId,
        });
        pr.EnsureSuccessStatusCode();
        var id = J(await pr.Content.ReadAsStringAsync()).GetProperty("id").GetString()!;
        (await dogrulayici.PostAsync($"/api/partnerships/{id}/accept", null)).EnsureSuccessStatusCode();
        return id;
    }

    /// <summary>H68: "Logged company has deleted partnership" bildirimine abone doğrulayıcı, şirket ortaklığı silince e-posta alır.</summary>
    [Fact]
    public async Task H68_subscribed_verifier_is_emailed_when_company_deletes_partnership()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var me = J(await dogrulayici.GetStringAsync("/api/config/users")).GetProperty("users")[0];
        // arayüzdeki doğrulayıcı listesinde 1 = "Logged company has deleted partnership with verifier"
        (await dogrulayici.PutAsJsonAsync($"/api/config/users/{me.GetProperty("id").GetString()}", new
        {
            fullName = "Doğrulayıcı Yöneticisi", email = "dogrulayici@mrv.local", telephone = "+90 212 000 00 00", address = "Rıhtım Caddesi 1",
            city = "İstanbul", country = "Türkiye", notifications = new[] { 1 },
        })).EnsureSuccessStatusCode();
        var partnership = await PartnershipAsync(sirket, dogrulayici, "h68");
        var before = factory.Mail?.Sent.Count ?? 0;
        (await sirket.DeleteAsync($"/api/partnerships/{partnership}")).EnsureSuccessStatusCode();
        Assert.Contains(factory.Mail!.Sent.Skip(before), m => m.To == "dogrulayici@mrv.local" && m.Subject.Contains("deleted the partnership"));
    }
}
