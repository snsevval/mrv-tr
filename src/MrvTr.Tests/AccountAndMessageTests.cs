using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>H50 (sistem yöneticisinin hesap yönetimi) ve H19 / H67 (mesaj panosu, uyarı geçmişi, duyurular).</summary>
public class AccountAndMessageTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    private static async Task<string> UserId(HttpClient admin, string userName) =>
        J(await admin.GetStringAsync("/api/admin/users")).GetProperty("users").EnumerateArray()
            .First(u => u.GetProperty("userName").GetString() == userName).GetProperty("id").GetString()!;

    [Fact]
    public async Task H50_admin_suspends_and_reactivates_an_account_with_audit_trail()
    {
        var admin = await LoginAsync("sistem");
        var victim = await LoginAsync("digersirket");   // açık oturum
        var id = await UserId(admin, "digersirket");

        // gerekçe zorunlu; kendi hesabını askıya alamaz; yönetici olmayan bu uçlara erişemez
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await admin.PostAsJsonAsync($"/api/admin/users/{id}/suspend", new { reason = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"/api/admin/users/{await UserId(admin, "sistem")}/suspend", new { reason = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await victim.GetAsync("/api/admin/users")).StatusCode);

        (await admin.PostAsJsonAsync($"/api/admin/users/{id}/suspend", new { reason = "Left the company" })).EnsureSuccessStatusCode();
        Assert.Equal("Suspended", J(await admin.GetStringAsync("/api/admin/users")).GetProperty("users").EnumerateArray()
            .First(u => u.GetProperty("id").GetString() == id).GetProperty("status").GetString());
        // açık oturum düşer, yeni giriş reddedilir
        Assert.Equal(HttpStatusCode.Unauthorized, (await victim.GetAsync("/api/auth/me")).StatusCode);
        var login = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { username = "digersirket", password = DbSeeder.DefaultPassword });
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Contains("suspended", J(await login.Content.ReadAsStringAsync()).GetProperty("message").GetString());

        (await admin.PostAsJsonAsync($"/api/admin/users/{id}/reactivate", new { reason = "Back" })).EnsureSuccessStatusCode();
        await LoginAsync("digersirket");
        var history = J(await admin.GetStringAsync($"/api/admin/users/{id}/history")).GetProperty("events").EnumerateArray().ToList();
        Assert.Equal(["Reactivated", "Suspended"], history.Select(e => e.GetProperty("action").GetString()));
        Assert.Equal("Left the company", history[1].GetProperty("reason").GetString());
    }

    [Fact]
    public async Task H50_admin_sends_password_reset_email()
    {
        var admin = await LoginAsync("sistem");
        var id = await UserId(admin, "dogrulayici");
        var before = factory.Mail?.Sent.Count ?? 0;
        (await admin.PostAsync($"/api/admin/users/{id}/send-password-reset", null)).EnsureSuccessStatusCode();
        Assert.Contains(factory.Mail!.Sent.Skip(before), m => m.To == "dogrulayici@mrv.local" && m.Subject.Contains("parola sıfırlama"));
        Assert.Contains(J(await admin.GetStringAsync($"/api/admin/users/{id}/history")).GetProperty("events").EnumerateArray(),
            e => e.GetProperty("action").GetString() == "PasswordResetSent");
    }

    [Fact]
    public async Task H19_report_events_reach_message_board_and_can_be_dismissed()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2019 });
        var id = J(await create.Content.ReadAsStringAsync()).GetProperty("id").GetString();
        (await sirket.PostAsJsonAsync($"/api/emission-reports/{id}/transition", new { trigger = "Gonder" })).EnsureSuccessStatusCode();
        // doğrulayıcının panosu: rapor gönderildi
        var vMsg = J(await dogrulayici.GetStringAsync("/api/messages")).GetProperty("active").EnumerateArray()
            .First(m => m.GetProperty("link").GetString() == $"#private/ereports/{id}");
        Assert.Contains("submitted to the verifier", vMsg.GetProperty("text").GetString());

        (await dogrulayici.PostAsJsonAsync($"/api/emission-reports/{id}/transition", new { trigger = "DuzeltmeIste", note = "Fuel data missing" })).EnsureSuccessStatusCode();
        var msgs = J(await sirket.GetStringAsync("/api/messages"));
        var m = msgs.GetProperty("active").EnumerateArray().First(x => x.GetProperty("link").GetString() == $"#private/ereports/{id}");
        Assert.Equal("Warning", m.GetProperty("level").GetString());
        Assert.Contains("Fuel data missing", m.GetProperty("text").GetString());

        // başkasının mesajı kapatılamaz; kendi mesajı kapatılınca panodan düşer, geçmişte kalır
        (await dogrulayici.PostAsJsonAsync("/api/messages/dismiss", new { ids = new[] { m.GetProperty("id").GetString() } })).EnsureSuccessStatusCode();
        Assert.Contains(J(await sirket.GetStringAsync("/api/messages")).GetProperty("active").EnumerateArray(), x => x.GetProperty("id").GetString() == m.GetProperty("id").GetString());
        (await sirket.PostAsJsonAsync("/api/messages/dismiss", new { ids = new[] { m.GetProperty("id").GetString() } })).EnsureSuccessStatusCode();
        var after = J(await sirket.GetStringAsync("/api/messages"));
        Assert.DoesNotContain(after.GetProperty("active").EnumerateArray(), x => x.GetProperty("id").GetString() == m.GetProperty("id").GetString());
        Assert.Contains(after.GetProperty("history").EnumerateArray(), x => x.GetProperty("id").GetString() == m.GetProperty("id").GetString()
            && x.GetProperty("dismissedAt").ValueKind != JsonValueKind.Null);
    }

    [Fact]
    public async Task H19_admin_announcement_reaches_its_audience_only()
    {
        var admin = await LoginAsync("sistem");
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        Assert.Equal(HttpStatusCode.Forbidden, (await sirket.PostAsJsonAsync("/api/admin/announcements", new { text = "x" })).StatusCode);
        var r = await admin.PostAsJsonAsync("/api/admin/announcements", new { text = "Planned maintenance on Sunday 02:00-04:00", level = "Warning", audience = "Dogrulayici" });
        r.EnsureSuccessStatusCode();
        Assert.Contains(J(await dogrulayici.GetStringAsync("/api/messages")).GetProperty("active").EnumerateArray(),
            m => m.GetProperty("text").GetString()!.StartsWith("Planned maintenance") && m.GetProperty("announcement").GetBoolean());
        Assert.DoesNotContain(J(await sirket.GetStringAsync("/api/messages")).GetProperty("active").EnumerateArray(),
            m => m.GetProperty("text").GetString()!.StartsWith("Planned maintenance"));
        Assert.Single(J(await admin.GetStringAsync("/api/admin/announcements")).GetProperty("announcements").EnumerateArray());
    }
}
