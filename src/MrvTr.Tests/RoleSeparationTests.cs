using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// Kurum içi roller (rapor Tablo 40–41): hazırlayıcı veriyi ve taslakları hazırlar; belgeyi bir sonraki aşamaya taşıyan bağlayıcı
/// adımları (gönderme, doğrulama sonucu, idareye sunma, idari karar…) yalnız onaylayıcı ya da kurum yöneticisi atar. Rolü kurum
/// yöneticisi verir. Hazırlayıcıya bu adımlar sunulmaz; denerse 403 approver_required ve deneme belgenin geçmişine yazılır.
/// </summary>
public class RoleSeparationTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private async Task<HttpClient> LoginAsync(string username, string password = DbSeeder.DefaultPassword)
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username, password })).EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;

    /// <summary>Kurum yöneticisi kullanıcı ekler (rol verilmezse hazırlayıcı); kullanıcı ilk girişte parolasını değiştirir.</summary>
    private async Task<HttpClient> CreatedUserAsync(HttpClient admin, string userName, string? role)
    {
        var add = await admin.PostAsJsonAsync("/api/config/users", new
        {
            userName, fullName = userName, password = "Gecici!123", email = $"{userName}@example.com",
            telephone = "2120000000", address = "Adres", city = "İstanbul", country = "Türkiye", role,
        });
        Assert.True(add.IsSuccessStatusCode, await add.Content.ReadAsStringAsync());
        var client = await LoginAsync(userName, "Gecici!123");
        (await client.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = "Gecici!123", newPassword = "Yeni!12345", retypePassword = "Yeni!12345" })).EnsureSuccessStatusCode();
        return client;
    }

    [Fact]
    public async Task A_preparer_prepares_and_only_an_approver_takes_the_binding_steps()
    {
        var admin = await LoginAsync("sirket");
        var preparer = await CreatedUserAsync(admin, "hazir.kullanici", null);
        var approver = await CreatedUserAsync(admin, "onay.kullanici", "Onaylayici");
        var users = (await Json(await admin.GetAsync("/api/config/users"))).GetProperty("users").EnumerateArray().ToList();
        string Role(string name) => users.Single(u => u.GetProperty("userName").GetString() == name).GetProperty("role").GetString()!;
        Assert.Equal("Hazirlayici", Role("hazir.kullanici"));
        Assert.Equal("Onaylayici", Role("onay.kullanici"));
        Assert.Equal("KurumYoneticisi", Role("sirket"));

        // rapor: hazırlayıcı oluşturur (hazırlık), gönderim ona sunulmaz ve reddedilir
        var created = await preparer.PostAsJsonAsync("/api/emission-reports", new { imo = "9308182", regime = "Mrv", period = 2021 });
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());
        var reportId = (await Json(created)).GetProperty("id").GetString();
        var asPreparer = await Json(await preparer.GetAsync($"/api/emission-reports/{reportId}"));
        Assert.DoesNotContain("Gonder", asPreparer.GetProperty("availableTriggers").EnumerateArray().Select(t => t.GetString()));
        Assert.Contains("Gonder", (await Json(await approver.GetAsync($"/api/emission-reports/{reportId}"))).GetProperty("availableTriggers")
            .EnumerateArray().Select(t => t.GetString()));

        var denied = await preparer.PostAsJsonAsync($"/api/emission-reports/{reportId}/transition", new { trigger = "Gonder" });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var error = await Json(denied);
        Assert.Equal("approver_required", error.GetProperty("code").GetString());
        Assert.Equal("Only an approver or the administrator of your organisation can take this step. Preparers can prepare the data and the drafts.",
            error.GetProperty("message").GetString());
        Assert.Contains((await Json(await admin.GetAsync($"/api/emission-reports/{reportId}"))).GetProperty("events").EnumerateArray(),
            e => e.GetProperty("rejected").GetBoolean() && e.GetProperty("trigger").GetString() == "Gonder");   // deneme geçmişte

        var submitted = await approver.PostAsJsonAsync($"/api/emission-reports/{reportId}/transition", new { trigger = "Gonder" });
        Assert.True(submitted.IsSuccessStatusCode, await submitted.Content.ReadAsStringAsync());

        // izleme planı: hazırlayıcı taslağı hazırlar ve silebilir, doğrulayıcıya gönderemez
        var plan = await preparer.PostAsJsonAsync("/api/monitoring-plans", new { imo = "9308182", regime = "FuelEu", title = "Hazırlık" });
        Assert.True(plan.IsSuccessStatusCode, await plan.Content.ReadAsStringAsync());
        var planId = (await Json(plan)).GetProperty("id").GetString();
        var planTriggers = (await Json(await preparer.GetAsync($"/api/monitoring-plans/{planId}"))).GetProperty("availableTriggers")
            .EnumerateArray().Select(t => t.GetString()).ToList();
        Assert.Contains("Sil", planTriggers);
        Assert.DoesNotContain("DogrulayiciyaGonder", planTriggers);
        var planDenied = await preparer.PostAsJsonAsync($"/api/monitoring-plans/{planId}/submit", new { });
        Assert.Equal(HttpStatusCode.Forbidden, planDenied.StatusCode);
        Assert.Equal("approver_required", (await Json(planDenied)).GetProperty("code").GetString());

        // doğrulayıcı: hazırlayıcı (incelemeci) doğrulamaya başlar, sonucu veremez; kurum yöneticisi verir
        var verifierAdmin = await LoginAsync("dogrulayici");
        var reviewer = await CreatedUserAsync(verifierAdmin, "inceleme.kullanici", null);
        var started = await reviewer.PostAsJsonAsync($"/api/emission-reports/{reportId}/transition", new { trigger = "DogrulamayaBasla" });
        Assert.True(started.IsSuccessStatusCode, await started.Content.ReadAsStringAsync());
        Assert.DoesNotContain("Dogrula", (await Json(await reviewer.GetAsync($"/api/emission-reports/{reportId}"))).GetProperty("availableTriggers")
            .EnumerateArray().Select(t => t.GetString()));
        var verdict = await reviewer.PostAsJsonAsync($"/api/emission-reports/{reportId}/transition", new { trigger = "DuzeltmeIste", note = "x" });
        Assert.Equal(HttpStatusCode.Forbidden, verdict.StatusCode);
        Assert.Equal("approver_required", (await Json(verdict)).GetProperty("code").GetString());
        var byAdmin = await verifierAdmin.PostAsJsonAsync($"/api/emission-reports/{reportId}/transition", new { trigger = "DuzeltmeIste", note = "x" });
        Assert.True(byAdmin.IsSuccessStatusCode, await byAdmin.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Only_the_organisation_administrator_assigns_roles()
    {
        var admin = await LoginAsync("sirket");
        var user = await CreatedUserAsync(admin, "rol.kullanici", "SaltOkuyucu");
        var users = (await Json(await admin.GetAsync("/api/config/users"))).GetProperty("users").EnumerateArray().ToList();
        var id = users.Single(u => u.GetProperty("userName").GetString() == "rol.kullanici").GetProperty("id").GetString();
        var adminId = users.Single(u => u.GetProperty("userName").GetString() == "sirket").GetProperty("id").GetString();
        object Edit(string role) => new
        {
            fullName = "rol.kullanici", email = "rol.kullanici@example.com", telephone = "2120000000", address = "Adres", city = "İstanbul",
            country = "Türkiye", role,
        };

        // kullanıcı kendi rolünü yükseltemez
        Assert.Equal(HttpStatusCode.Forbidden, (await user.PutAsJsonAsync($"/api/config/users/{id}", Edit("Onaylayici"))).StatusCode);
        // kurum yöneticisi rolü verilemez; kurum yöneticisinin rolü değiştirilemez
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/config/users/{id}", Edit("KurumYoneticisi"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsJsonAsync($"/api/config/users/{adminId}", new
        {
            fullName = "Şirket", email = "sirket@example.com", telephone = "2120000000", address = "Adres", city = "İstanbul", country = "Türkiye",
            role = "Hazirlayici",
        })).StatusCode);

        // kurum yöneticisi rol verir; yeni rol hemen geçerli (salt okuyucu → onaylayıcı)
        Assert.Equal(HttpStatusCode.Forbidden, (await user.PostAsJsonAsync("/api/emission-reports", new { imo = "9308182", regime = "Mrv", period = 2020 })).StatusCode);
        var changed = await admin.PutAsJsonAsync($"/api/config/users/{id}", Edit("Onaylayici"));
        Assert.True(changed.IsSuccessStatusCode, await changed.Content.ReadAsStringAsync());
        Assert.Equal("Onaylayici", (await Json(await user.GetAsync("/api/auth/me"))).GetProperty("orgRole").GetString());
        Assert.True((await user.PostAsJsonAsync("/api/emission-reports", new { imo = "9308182", regime = "Mrv", period = 2020 })).IsSuccessStatusCode);

        // rol değişikliği denetim izinde
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MrvTrDbContext>();
        Assert.True(await db.AuditEntries.AnyAsync(a => a.EntityId == id && a.Action == "Modified"));
    }
}
