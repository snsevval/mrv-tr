using MrvTr.Infrastructure.Email;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>E-posta dili (alıcının arayüz dili; bilinmiyorsa Türkçe) ve E2 (kullanıcı / akreditasyon pasifleştirme; kayıt silinmez).</summary>
public class LanguageAndDeactivationTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    private async Task<HttpClient> LoginAsync(string user, string password = DbSeeder.DefaultPassword, string? lang = null)
    {
        var c = factory.CreateClient();
        if (lang is not null) c.DefaultRequestHeaders.Add("X-Mrv-Lang", lang);
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password })).EnsureSuccessStatusCode();
        return c;
    }

    private async Task<string?> LangClaim(string userName)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MrvTrDbContext>();
        var id = await db.Users.Where(u => u.UserName == userName).Select(u => u.Id).FirstAsync();
        return await db.UserClaims.Where(c => c.UserId == id && c.ClaimType == MrvTr.Infrastructure.Email.EmailSender.LangClaim).Select(c => c.ClaimValue).FirstOrDefaultAsync();
    }

    [Fact]
    public async Task Email_goes_in_the_recipients_language_turkish_by_default()
    {
        var anon = factory.CreateClient();
        var before = factory.Mail!.Sent.Count;
        (await anon.PostAsJsonAsync("/api/auth/forgot-username", new { email = "digersirket@mrv.local" })).EnsureSuccessStatusCode();
        Assert.Contains(factory.Mail.Sent.Skip(before), m => m.Subject == "[MRV-TR] MRV-TR kullanıcı adınız");
        factory.Mail.Lang["digersirket@mrv.local"] = "en";
        before = factory.Mail.Sent.Count;
        (await anon.PostAsJsonAsync("/api/auth/forgot-username", new { email = "digersirket@mrv.local" })).EnsureSuccessStatusCode();
        Assert.Contains(factory.Mail.Sent.Skip(before), m => m.Subject == "[MRV-TR] Username for MRV-TR");
        factory.Mail.Lang.TryRemove("digersirket@mrv.local", out _);
    }

    [Fact]
    public async Task Interface_language_is_remembered_for_emails()
    {
        var c = await LoginAsync("idare", lang: "en");
        Assert.Equal("en", await LangClaim("idare"));
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        req.Headers.Add("X-Mrv-Lang", "tr");
        (await c.SendAsync(req)).EnsureSuccessStatusCode();
        Assert.Equal("tr", await LangClaim("idare"));
    }

    [Fact]
    public async Task E2_organisation_admin_deactivates_and_reactivates_a_user()
    {
        var admin = await LoginAsync("sirket");
        (await admin.PostAsJsonAsync("/api/config/users", new
        {
            userName = "pasif.kullanici", fullName = "Pasif Kullanıcı", password = "Gecici!123", email = "pasif@example.com",
            telephone = "212000000", address = "Adres", city = "İstanbul", country = "Türkiye",
        })).EnsureSuccessStatusCode();
        var users = J(await admin.GetStringAsync("/api/config/users")).GetProperty("users");
        var id = users.EnumerateArray().First(u => u.GetProperty("userName").GetString() == "pasif.kullanici").GetProperty("id").GetString();
        var me = users.EnumerateArray().First(u => u.GetProperty("userName").GetString() == "sirket").GetProperty("id").GetString();

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/config/users/{me}/deactivate", null)).StatusCode);
        var other = await LoginAsync("digersirket");
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/config/users/{id}/deactivate", null)).StatusCode);

        (await admin.PostAsync($"/api/config/users/{id}/deactivate", null)).EnsureSuccessStatusCode();
        var row = J(await admin.GetStringAsync("/api/config/users")).GetProperty("users").EnumerateArray().First(u => u.GetProperty("id").GetString() == id);
        Assert.Equal("Inactive", row.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Object, row.GetProperty("deactivated").ValueKind);
        var login = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { username = "pasif.kullanici", password = "Gecici!123" });
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Contains("deactivated", await login.Content.ReadAsStringAsync());
        // pasif kullanıcıya e-posta gitmez (gerçek gönderici; test kaydedicisi değil)
        using (var scope = factory.Services.CreateScope())
        {
            var probe = new ProbeSender(scope.ServiceProvider.GetRequiredService<MrvTrDbContext>());
            Assert.False((await probe.Check("pasif@example.com")).active);
            Assert.Equal(("tr", true), await probe.Check("sirket@mrv.local"));
        }

        (await admin.PostAsync($"/api/config/users/{id}/reactivate", null)).EnsureSuccessStatusCode();
        Assert.True((await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { username = "pasif.kullanici", password = "Gecici!123" })).IsSuccessStatusCode);
    }

    [Fact]
    public async Task E2_verifier_deactivates_an_accreditation_record_which_is_kept_but_not_counted()
    {
        var c = await LoginAsync("dogrulayici");
        var add = await c.PostAsJsonAsync("/api/config/verifiers", new { number = "777", name = "E2 Doğrulama", address = "Adres",
            city = "Ankara", country = "Türkiye", principalPlaceOfBusiness = "Ankara" });
        var vid = J(await add.Content.ReadAsStringAsync()).GetProperty("id").GetString();
        var a1 = J(await (await c.PostAsJsonAsync($"/api/config/verifiers/{vid}/accreditations", new
            { number = "E2-1", nab = "TÜRKAK", accreditationDate = "2020-01-01", active = true, notify = false })).Content.ReadAsStringAsync());
        var a2 = J(await (await c.PostAsJsonAsync($"/api/config/verifiers/{vid}/accreditations", new
            { number = "E2-2", nab = "TÜRKAK", accreditationDate = "2024-01-01", active = false, notify = false })).Content.ReadAsStringAsync());
        var id1 = a1.GetProperty("id").GetString(); var id2 = a2.GetProperty("id").GetString();

        (await c.PostAsync($"/api/config/verifiers/{vid}/accreditations/{id1}/deactivate", null)).EnsureSuccessStatusCode();
        var list = J(await c.GetStringAsync($"/api/config/verifiers/{vid}/accreditations")).GetProperty("accreditations").EnumerateArray().ToList();
        var r1 = list.First(x => x.GetProperty("id").GetString() == id1); var r2 = list.First(x => x.GetProperty("id").GetString() == id2);
        Assert.Equal(2, list.Count);                                             // kayıt silinmedi
        Assert.NotEqual(JsonValueKind.Null, r1.GetProperty("deactivatedAt").ValueKind);
        Assert.False(r1.GetProperty("active").GetBoolean());
        Assert.True(r2.GetProperty("active").GetBoolean());                      // geçerli diğer kayıt etkin oldu
        Assert.Equal(HttpStatusCode.Conflict, (await c.PutAsJsonAsync($"/api/config/verifiers/{vid}/accreditations/{id1}", new
            { number = "E2-1", nab = "TÜRKAK", accreditationDate = "2020-01-01", active = true, notify = false })).StatusCode);

        (await c.PostAsync($"/api/config/verifiers/{vid}/accreditations/{id1}/reactivate", null)).EnsureSuccessStatusCode();
        list = J(await c.GetStringAsync($"/api/config/verifiers/{vid}/accreditations")).GetProperty("accreditations").EnumerateArray().ToList();
        Assert.Equal(JsonValueKind.Null, list.First(x => x.GetProperty("id").GetString() == id1).GetProperty("deactivatedAt").ValueKind);
    }

    private sealed class ProbeSender(MrvTrDbContext db) : MrvTr.Infrastructure.Email.EmailSender(
        new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build(),
        Microsoft.Extensions.Logging.Abstractions.NullLogger<MrvTr.Infrastructure.Email.EmailSender>.Instance, null, db)
    {
        public Task<(string lang, bool active)> Check(string email) => RecipientAsync(email);
    }
}
