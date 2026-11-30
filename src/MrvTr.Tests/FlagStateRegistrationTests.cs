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

    private async Task<HttpClient> RegisterConfirmed(string name, string email, string user, string country)
    {
        var c = factory.CreateClient();
        var reg = await c.PostAsJsonAsync("/api/registration", new
        {
            name, email, retypeEmail = email, registeringAs = "Flag State", telephone = "123456", address = "Street 1", city = "City", country, notRobot = true,
        });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var link = J(await reg.Content.ReadAsStringAsync()).GetProperty("activationLink").GetString()!;
        (await c.PostAsJsonAsync("/api/registration/activate", new { token = link[(link.LastIndexOf('/') + 1)..], username = user,
            password = "Deneme!123", retypePassword = "Deneme!123" })).EnsureSuccessStatusCode();
        var admin = factory.CreateClient();
        (await admin.PostAsJsonAsync("/api/auth/login", new { username = "sistem", password = "Deneme!123" })).EnsureSuccessStatusCode();
        var id = J(await admin.GetStringAsync("/api/admin/flag-states")).GetProperty("flagStates").EnumerateArray()
            .First(x => x.GetProperty("userName").GetString() == user).GetProperty("id").GetString();
        (await admin.PostAsync($"/api/admin/flag-states/{id}/confirm", null)).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = "Deneme!123" })).EnsureSuccessStatusCode();
        return c;
    }

    private static object NewUser(string userName, string[] flags) => new
    {
        userName, fullName = "Ingrid Breguet", password = "Deneme!123", email = userName + "@mar-admin.example", telephone = "325452458",
        address = "Rue de Rivoli, 75001", city = "Paris", country = "ignored", flags,
    };

    [Fact]
    public async Task One_self_registered_flag_state_per_country_and_created_users_get_country_flags()
    {
        var c = await RegisterConfirmed("Marie-Paule Pierlot", "mpp@mar-admin.example", "mppierlot", "France");
        var dup = await factory.CreateClient().PostAsJsonAsync("/api/registration", new
        {
            name = "Other", email = "other@mar-admin.example", retypeEmail = "other@mar-admin.example", registeringAs = "Flag State",
            telephone = "1", address = "a", city = "Paris", country = "France", notRobot = true,
        });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        var users = J(await c.GetStringAsync("/api/config/users"));
        Assert.Equal(new[] { "France", "French Polynesia (FR)", "French Southern Territories (FR)" },
            users.GetProperty("availableFlags").EnumerateArray().Select(x => x.GetString()).ToArray());
        var self = users.GetProperty("users").EnumerateArray().Single();
        Assert.Equal(3, self.GetProperty("flags").GetArrayLength());                       // kayıtlı kullanıcı: ülkenin tüm bayrakları
        Assert.Equal("Sistem İşletmecisi", self.GetProperty("confirmedBy").GetProperty("by").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/config/users", NewUser("nofl", []))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/config/users", NewUser("tr", ["Türkiye"]))).StatusCode);
        (await c.PostAsJsonAsync("/api/config/users", NewUser("ibreguet", ["French Polynesia (FR)"]))).EnsureSuccessStatusCode();
        var created = J(await c.GetStringAsync("/api/config/users")).GetProperty("users").EnumerateArray()
            .First(u => u.GetProperty("userName").GetString() == "ibreguet");
        Assert.Equal(new[] { "French Polynesia (FR)" }, created.GetProperty("flags").EnumerateArray().Select(x => x.GetString()).ToArray());
        Assert.Equal("France", created.GetProperty("country").GetString());
    }

    [Fact]
    public async Task Flag_state_my_fleet_lists_ships_of_its_flags_only()
    {
        var c = await RegisterConfirmed("Malta Flag", "flag@transport.example", "mtflag", "Malta");
        var ships = J(await c.GetStringAsync("/api/ships")).GetProperty("ships").EnumerateArray().ToList();
        Assert.NotEmpty(ships);
        Assert.All(ships, s => Assert.Equal("Malta", s.GetProperty("flag").GetString()));

        // oluşturulan kullanıcı: yalnız atanan bayraklar
        (await c.PostAsJsonAsync("/api/config/users", NewUser("mtuser", ["Malta"]))).EnsureSuccessStatusCode();
        var u = factory.CreateClient();
        (await u.PostAsJsonAsync("/api/auth/login", new { username = "mtuser", password = "Deneme!123" })).EnsureSuccessStatusCode();
        (await u.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = "Deneme!123", newPassword = "Deneme!456", retypePassword = "Deneme!456" })).EnsureSuccessStatusCode();
        Assert.Equal(ships.Count, J(await u.GetStringAsync("/api/ships")).GetProperty("count").GetInt32());
    }
}
