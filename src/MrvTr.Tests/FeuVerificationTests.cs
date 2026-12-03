using MrvTr.Domain;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MrvTr.Tests;

/// <summary>
/// THETIS "FEU Report Verification": açık doğrulama bulgusu varken Verified as Satisfactory olmaz; FuelEU VR (DoC yok);
/// FEU RP + VR Satisfactory → Initial Compliance Balance (Valid); rapordaki sonraki işlem ICB'yi Invalid yapar.
/// </summary>
public class FeuVerificationTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    private async Task<HttpClient> Login(string u)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = u, password = "Deneme!123" })).EnsureSuccessStatusCode();
        return c;
    }

    [Fact]
    public async Task Verifier_verifies_feu_report_and_generates_initial_compliance_balance()
    {
        var sirket = await Login("sirket");
        var dogrulayici = await Login("dogrulayici");
        var verifierId = J(await dogrulayici.GetStringAsync("/api/auth/me")).GetProperty("organizationId").GetString();
        // THETIS: doğrulayıcı gemiye atanmadan önce ortaklık kurulmuş olmalı
        Assert.Equal(System.Net.HttpStatusCode.UnprocessableEntity,
            (await sirket.PostAsJsonAsync("/api/fleet/ships/9126742/assign-verifier", new { verifierId, regime = "FuelEu" })).StatusCode);
        var preq = await sirket.PostAsJsonAsync("/api/partnerships", new
        {
            companyRef = "feu-1", companyNumber = "1", companyName = "Örnek Denizcilik", companyCountry = "Türkiye",
            verifierNumber = "343", verifierName = "Örnek Doğrulama Kuruluşu", verifierCountry = "Türkiye", accreditation = "x", verifierId,
        });
        preq.EnsureSuccessStatusCode();
        (await dogrulayici.PostAsync($"/api/partnerships/{J(await preq.Content.ReadAsStringAsync()).GetProperty("id").GetString()}/accept", null)).EnsureSuccessStatusCode();
        (await sirket.PostAsJsonAsync("/api/fleet/ships/9126742/assign-verifier", new { verifierId, regime = "FuelEu" })).EnsureSuccessStatusCode();
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "FuelEu", period = 2025 });
        create.EnsureSuccessStatusCode();
        var id = J(await create.Content.ReadAsStringAsync()).GetProperty("id").GetString();
        Task<HttpResponseMessage> Tr(HttpClient c, string t) => c.PostAsJsonAsync($"/api/emission-reports/{id}/transition", new { trigger = t });

        (await Tr(sirket, "Gonder")).EnsureSuccessStatusCode();
        var add = await dogrulayici.PostAsJsonAsync($"/api/emission-reports/{id}/findings",
            new { finding = "NonConformity", status = "Open", description = "Fuel consumer missing" });
        var findingId = J(await add.Content.ReadAsStringAsync()).GetProperty("id").GetString();
        Assert.Equal(HttpStatusCode.Conflict, (await Tr(dogrulayici, "Dogrula")).StatusCode);
        (await dogrulayici.PutAsJsonAsync($"/api/emission-reports/{id}/findings/{findingId}",
            new { finding = "NonConformity", status = "Closed", description = "Fuel consumer added" })).EnsureSuccessStatusCode();
        (await Tr(dogrulayici, "Dogrula")).EnsureSuccessStatusCode();

        // VR yokken ICB üretilemez
        Assert.False(J(await dogrulayici.GetStringAsync($"/api/emission-reports/{id}/icb")).GetProperty("canGenerate").GetBoolean());
        var today = TurkeyTime.Today.ToString("yyyy-MM-dd");
        var vr = await dogrulayici.PostAsJsonAsync($"/api/emission-reports/{id}/verification-reports",
            new { mpNotInThetis = true, vrDate = today, leadAuditor = "Chris, Verifier, lead auditor", docIssueDate = today });
        vr.EnsureSuccessStatusCode();
        var v = J(await vr.Content.ReadAsStringAsync());
        Assert.Equal("Satisfactory", v.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, v.GetProperty("docIssueDate").ValueKind);   // FuelEU VR: DoC yok
        Assert.Equal("Chris, Verifier, lead auditor", v.GetProperty("leadAuditor").GetString());

        (await dogrulayici.PutAsJsonAsync($"/api/emission-reports/{id}/icb-inputs",
            new { icb = (double?)null, bankedSurplus = 0, advanceSurplus = 0, penaltyYears = 0, nonCompliantPortCalls = 0 })).EnsureSuccessStatusCode();
        var info = J(await dogrulayici.GetStringAsync($"/api/emission-reports/{id}/icb"));
        Assert.True(info.GetProperty("canGenerate").GetBoolean());
        object Icb(double icb, string obs) => new
        {
            ghgIntensity = 6.94, energyExclOps = 58913.45, energyRfnbo = 0, energyOps = 1714.32, energySse = 1714.32,
            icb, bankedSurplus = 0, advanceSurplus = 0, penaltyYears = 0, nonCompliantPortCalls = 0, observations = obs,
        };
        // B23: hesaplanandan farklı ICB gerekçesiz kabul edilmez; sunucu hesaplanan değeri bildirir
        var arbitrary = await dogrulayici.PostAsJsonAsync($"/api/emission-reports/{id}/icb", Icb(123456789, ""));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, arbitrary.StatusCode);
        var calculated = J(await arbitrary.Content.ReadAsStringAsync()).GetProperty("calculated").GetDouble();
        var gen = await dogrulayici.PostAsJsonAsync($"/api/emission-reports/{id}/icb", Icb(calculated, ""));
        gen.EnsureSuccessStatusCode();
        Assert.Equal("Valid", J(await gen.Content.ReadAsStringAsync()).GetProperty("status").GetString());
        Assert.Equal(calculated, J(await gen.Content.ReadAsStringAsync()).GetProperty("icb").GetDouble());
        // gerekçeli düzeltme kabul edilir; önceki ICB geçersiz olur (tek geçerli bakiye)
        var fixedIcb = await dogrulayici.PostAsJsonAsync($"/api/emission-reports/{id}/icb", Icb(calculated - 1.5, "Bunker delivery note correction"));
        fixedIcb.EnsureSuccessStatusCode();
        Assert.Contains("Calculated ICB", J(await fixedIcb.Content.ReadAsStringAsync()).GetProperty("observations").GetString());
        var both = J(await dogrulayici.GetStringAsync($"/api/emission-reports/{id}/icb")).GetProperty("versions").EnumerateArray().ToList();
        Assert.Single(both, v => v.GetProperty("status").GetString() == "Valid");
        Assert.Equal(HttpStatusCode.Forbidden, (await sirket.PostAsJsonAsync($"/api/emission-reports/{id}/icb", new { icb = 1 })).StatusCode);

        // FEU raporunda yeni işlem → ICB Invalid
        (await dogrulayici.PostAsJsonAsync($"/api/emission-reports/{id}/versions", new { observations = "re-check" })).EnsureSuccessStatusCode();
        var after = J(await sirket.GetStringAsync($"/api/emission-reports/{id}/icb")).GetProperty("versions");
        Assert.Equal("Invalid", after[0].GetProperty("status").GetString());
        Assert.Equal("Full", after[0].GetProperty("partial").GetBoolean() ? "Partial" : "Full");
    }
}
