using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MrvTr.Tests;

/// <summary>THETIS "I have forgotten my password / username": sıfırlama bağlantısı ile yeni parola, kullanıcı adı e-postası.</summary>
public class AccountRecoveryTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    [Fact]
    public async Task Password_is_reset_through_the_emailed_link_and_username_is_sent()
    {
        var c = factory.CreateClient();
        // bilinmeyen kullanıcı için de aynı yanıt (hesap varlığı sızdırılmaz)
        var unknown = await c.PostAsJsonAsync("/api/auth/forgot-password", new { login = "yok-boyle-biri" });
        unknown.EnsureSuccessStatusCode();
        Assert.Equal(JsonValueKind.Null, J(await unknown.Content.ReadAsStringAsync()).GetProperty("resetLink").ValueKind);

        var r = await c.PostAsJsonAsync("/api/auth/forgot-password", new { login = "digersirket" });
        r.EnsureSuccessStatusCode();
        Assert.Contains(factory.Mail!.Sent, m => m.To == "digersirket@mrv.local" && m.Subject == "[THETIS-MRV] Password reset for THETIS MRV");
        var link = J(await r.Content.ReadAsStringAsync()).GetProperty("resetLink").GetString()!;
        var parts = link.Split('/');
        var userId = Uri.UnescapeDataString(parts[^2]); var token = Uri.UnescapeDataString(parts[^1]);

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/auth/reset-password",
            new { userId, token = "bozuk", password = "Yeni!Parola1", retypePassword = "Yeni!Parola1" })).StatusCode);
        (await c.PostAsJsonAsync("/api/auth/reset-password", new { userId, token, password = "Yeni!Parola1", retypePassword = "Yeni!Parola1" })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/auth/login", new { username = "digersirket", password = "Deneme!123" })).StatusCode);
        (await c.PostAsJsonAsync("/api/auth/login", new { username = "digersirket", password = "Yeni!Parola1" })).EnsureSuccessStatusCode();
        // aynı bağlantı ikinci kez kullanılamaz
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/auth/reset-password",
            new { userId, token, password = "Baska!Parola2", retypePassword = "Baska!Parola2" })).StatusCode);

        var u = await c.PostAsJsonAsync("/api/auth/forgot-username", new { email = "digersirket@mrv.local" });
        u.EnsureSuccessStatusCode();
        Assert.Contains(factory.Mail!.Sent, m => m.To == "digersirket@mrv.local" && m.Subject == "[THETIS-MRV] Username for THETIS MRV");
    }
}
