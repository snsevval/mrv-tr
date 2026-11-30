using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MrvTr.Tests;

/// <summary>THETIS "Add User": created user ilk girişte parolasını değiştirir; ortaklık kuramaz, başka kullanıcı ekleyemez.</summary>
public class CreatedUserTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Fact]
    public async Task Created_user_must_change_password_and_cannot_manage_partnerships()
    {
        var admin = factory.CreateClient();
        (await admin.PostAsJsonAsync("/api/auth/login", new { username = "dogrulayici", password = "Deneme!123" })).EnsureSuccessStatusCode();
        (await admin.PostAsJsonAsync("/api/config/users", new
        {
            userName = "martha.gomes", fullName = "Martha Gomes", password = "Gecici!123", email = "martha.gomes@example.com",
            telephone = "213445213", address = "Av. da Liberdade 423", city = "Lisbon", country = "Portugal",
        })).EnsureSuccessStatusCode();

        var c = factory.CreateClient();
        var login = await c.PostAsJsonAsync("/api/auth/login", new { username = "martha.gomes", password = "Gecici!123" });
        login.EnsureSuccessStatusCode();
        var me = JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement;
        Assert.True(me.GetProperty("mustChangePassword").GetBoolean());
        Assert.True(me.GetProperty("createdUser").GetBoolean());

        // parola değişmeden iş API'leri kapalı
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/ships")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await c.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = "Yanlis!123", newPassword = "Yeni!12345", retypePassword = "Yeni!12345" })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await c.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = "Gecici!123", newPassword = "Yeni!12345", retypePassword = "Yeni!12346" })).StatusCode);
        var changed = await c.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = "Gecici!123", newPassword = "Yeni!12345", retypePassword = "Yeni!12345" });
        changed.EnsureSuccessStatusCode();
        Assert.False(JsonDocument.Parse(await changed.Content.ReadAsStringAsync()).RootElement.GetProperty("mustChangePassword").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/ships")).StatusCode);

        // created user: kullanıcı ekleyemez, ortaklık yanıtlayamaz
        Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsJsonAsync("/api/config/users", new
        {
            userName = "x.user", fullName = "X", password = "Deneme!123", email = "x@example.com", telephone = "1", address = "a", city = "b", country = "Portugal",
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsync($"/api/partnerships/{Guid.NewGuid()}/accept", null)).StatusCode);

        // yeni parolayla tekrar giriş → artık zorunluluk yok
        var c2 = factory.CreateClient();
        var again = await c2.PostAsJsonAsync("/api/auth/login", new { username = "martha.gomes", password = "Yeni!12345" });
        again.EnsureSuccessStatusCode();
        Assert.False(JsonDocument.Parse(await again.Content.ReadAsStringAsync()).RootElement.GetProperty("mustChangePassword").GetBoolean());
    }
}
