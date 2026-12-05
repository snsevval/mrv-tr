using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MrvTr.Tests;

/// <summary>THETIS ortaklık: şirket ister → doğrulayıcı (gözlemle) kabul eder; Revoke / Re-establish; geçmiş tutulur.</summary>
public class PartnershipTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    [Fact]
    public async Task Verifier_accepts_revokes_and_reestablishes_a_partnership()
    {
        var company = factory.CreateClient();
        (await company.PostAsJsonAsync("/api/auth/login", new { username = "sirket", password = "Deneme!123" })).EnsureSuccessStatusCode();
        // THETIS e-posta bildirimi: şirket "Verifier accepts a partnership request" (1) mesajını seçer
        var me = J(await company.GetStringAsync("/api/config/users")).GetProperty("users").EnumerateArray()
            .First(u => u.GetProperty("userName").GetString() == "sirket");
        (await company.PutAsJsonAsync($"/api/config/users/{me.GetProperty("id").GetString()}", new
        {
            fullName = me.GetProperty("name").GetString(), email = "sirket@mrv.local", telephone = "1", address = "a", city = "b", country = "Türkiye",
            notifications = new[] { 1 },
        })).EnsureSuccessStatusCode();
        var vid = J(await company.GetStringAsync("/api/fleet/verifiers")).GetProperty("verifiers")[0].GetProperty("id").GetString();
        var req = await company.PostAsJsonAsync("/api/partnerships", new
        {
            companyRef = "c-test-1", companyNumber = "5412542", companyName = "Mike Wood Shipping", companyCountry = "Portugal",
            verifierNumber = "343", verifierName = "Örnek Doğrulama Kuruluşu", verifierCountry = "Türkiye", accreditation = "x",
            verifierId = vid, companyNature = "ISM Company", companyAddress = "Av. da Liberdade 423, 2 Esq Lisboa", companyPpb = "Europa",
        });
        req.EnsureSuccessStatusCode();
        var id = J(await req.Content.ReadAsStringAsync()).GetProperty("id").GetString();

        var verifier = factory.CreateClient();
        (await verifier.PostAsJsonAsync("/api/auth/login", new { username = "dogrulayici", password = "Deneme!123" })).EnsureSuccessStatusCode();
        var d = J(await verifier.GetStringAsync($"/api/partnerships/{id}"));
        Assert.Equal("ISM Company", d.GetProperty("companyNature").GetString());
        Assert.Equal("Europa", d.GetProperty("companyPpb").GetString());
        Assert.False(string.IsNullOrEmpty(d.GetProperty("registeredBy").GetString()));

        // Pending: Revoke / Re-establish uygun değil
        Assert.Equal(HttpStatusCode.Conflict, (await verifier.PostAsync($"/api/partnerships/{id}/revoke", null)).StatusCode);
        (await verifier.PostAsJsonAsync($"/api/partnerships/{id}/accept", new { observation = "Contract 2017/12" })).EnsureSuccessStatusCode();
        Assert.Contains(factory.Mail!.Sent, m => m.To == "sirket@mrv.local"
            && m.Subject == "[MRV-TR] Doğrulayıcı Örnek Doğrulama Kuruluşu ortaklık talebinizi kabul etti");
        // revoke (4) seçilmedi → e-posta gitmez
        (await verifier.PostAsync($"/api/partnerships/{id}/revoke", null)).EnsureSuccessStatusCode();
        Assert.DoesNotContain(factory.Mail!.Sent, m => m.Subject.Contains("ortaklığı iptal etti"));
        Assert.Equal("Revoked", J(await company.GetStringAsync($"/api/partnerships/{id}")).GetProperty("status").GetString());
        (await verifier.PostAsync($"/api/partnerships/{id}/reestablish", null)).EnsureSuccessStatusCode();

        var hist = J(await verifier.GetStringAsync($"/api/partnerships/{id}")).GetProperty("history").EnumerateArray().ToList();
        Assert.Equal(["Re-establish", "Revoke", "Accept", "Request"], hist.Select(h => h.GetProperty("action").GetString()).ToArray());
        Assert.Equal("Contract 2017/12", hist[2].GetProperty("observation").GetString());
        Assert.Equal("Established", hist[0].GetProperty("status").GetString());

        // şirket tarafı: kurulmuş ortaklığı sonlandırır (temizlik)
        (await company.DeleteAsync($"/api/partnerships/{id}")).EnsureSuccessStatusCode();
    }
}
