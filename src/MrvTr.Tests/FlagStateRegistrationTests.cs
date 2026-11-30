using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MrvTr.Tests;

/// <summary>THETIS Flag State kaydı: aktivasyondan sonra sistem yöneticisi yasal yetkiyi onaylayana kadar giriş yapılamaz.</summary>
public class FlagStateRegistrationTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    [Fact]
    public async Task Flag_state_can_log_in_only_after_system_admin_confirmation()
    {
        var c = factory.CreateClient();
        var reg = await c.PostAsJsonAsync("/api/registration", new
        {
            name = "Monica Santos Gomes", email = "monica.gomes@maritime-ministry.example", retypeEmail = "monica.gomes@maritime-ministry.example",
            registeringAs = "Flag State", telephone = "+35121485698", address = "Avenida Lusiadas 34", city = "Lisbon", country = "Portugal", notRobot = true,
        });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var link = J(await reg.Content.ReadAsStringAsync()).GetProperty("activationLink").GetString()!;
        (await c.PostAsJsonAsync("/api/registration/activate", new { token = link[(link.LastIndexOf('/') + 1)..], username = "msgomes",
            password = "Deneme!123", retypePassword = "Deneme!123" })).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsJsonAsync("/api/auth/login", new { username = "msgomes", password = "Deneme!123" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/auth/me")).StatusCode);   // oturum açılmadı

        var admin = factory.CreateClient();
        (await admin.PostAsJsonAsync("/api/auth/login", new { username = "sistem", password = "Deneme!123" })).EnsureSuccessStatusCode();
        var fs = J(await admin.GetStringAsync("/api/admin/flag-states")).GetProperty("flagStates").EnumerateArray()
            .First(x => x.GetProperty("userName").GetString() == "msgomes");
        Assert.False(fs.GetProperty("confirmed").GetBoolean());
        Assert.Equal("Portugal", fs.GetProperty("country").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsync($"/api/admin/flag-states/{fs.GetProperty("id").GetString()}/confirm", null)).StatusCode);
        (await admin.PostAsync($"/api/admin/flag-states/{fs.GetProperty("id").GetString()}/confirm", null)).EnsureSuccessStatusCode();

        var login = await c.PostAsJsonAsync("/api/auth/login", new { username = "msgomes", password = "Deneme!123" });
        login.EnsureSuccessStatusCode();
        Assert.Equal("YetkiliIdare", J(await login.Content.ReadAsStringAsync()).GetProperty("workspace").GetString());
    }
}
