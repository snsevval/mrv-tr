using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MrvTr.Tests;

/// <summary>THETIS V01 Registration: kayıt formu → aktivasyon bağlantısı → kullanıcı adı/parola → giriş.</summary>
public class RegistrationTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static object Form(string email, bool robot = true, string retype = "") => new
    {
        name = "Vitor Helm", email, retypeEmail = retype == "" ? email : retype, registeringAs = "Verifier", telephone = "962548775",
        address = "Rua Santo Antonio 2", city = "Lisboa", country = "Portugal", notRobot = robot,
    };

    [Fact]
    public async Task Verifier_registers_activates_and_logs_in()
    {
        var c = factory.CreateClient();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await c.PostAsJsonAsync("/api/registration", Form("v@example.com", robot: false))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await c.PostAsJsonAsync("/api/registration", Form("v@example.com", retype: "x@example.com"))).StatusCode);

        var created = await c.PostAsJsonAsync("/api/registration", Form("vitor.helm@myverifier.com"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var link = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("activationLink").GetString()!;
        var token = link[(link.LastIndexOf('/') + 1)..];

        var info = JsonDocument.Parse(await c.GetStringAsync($"/api/registration/activation/{token}")).RootElement;
        Assert.Equal("Vitor Helm", info.GetProperty("name").GetString());

        var mismatch = await c.PostAsJsonAsync("/api/registration/activate", new { token, username = "vhelm", password = "Deneme!123", retypePassword = "Deneme!124" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, mismatch.StatusCode);
        (await c.PostAsJsonAsync("/api/registration/activate", new { token, username = "vhelm", password = "Deneme!123", retypePassword = "Deneme!123" })).EnsureSuccessStatusCode();

        // bağlantı tek kullanımlık
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"/api/registration/activation/{token}")).StatusCode);

        var login = await c.PostAsJsonAsync("/api/auth/login", new { username = "vhelm", password = "Deneme!123" });
        login.EnsureSuccessStatusCode();
        var me = JsonDocument.Parse(await login.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Dogrulayici", me.GetProperty("workspace").GetString());
        // yeni doğrulayıcının kurum künyesi henüz girilmedi → My Fleet uyarısı
        Assert.True(me.GetProperty("detailsPending").GetBoolean());
        Assert.Equal("Lisboa", me.GetProperty("city").GetString());

        // Config > Verifiers: künye yok → boş liste; zorunlu alan eksik → 422; kaydet → uyarı kalkar, akreditasyon bilgisi kalır
        var empty = JsonDocument.Parse(await c.GetStringAsync("/api/config/verifiers")).RootElement;
        Assert.Equal(0, empty.GetProperty("verifiers").GetArrayLength());
        var bad = await c.PostAsJsonAsync("/api/config/verifiers", new { name = "VH Veritas Portugal", address = "Av. da Liberdade 423", city = "Lisboa", country = "Portugal" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);
        var badLogo = await c.PostAsJsonAsync("/api/config/verifiers", new { number = "451", name = "VH Veritas Portugal", address = "Av. da Liberdade 423",
            city = "Lisboa", country = "Portugal", principalPlaceOfBusiness = "Portugal", logo = "data:text/html;base64,PGI+" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badLogo.StatusCode);
        var add = await c.PostAsJsonAsync("/api/config/verifiers", new { number = "451", name = "VH Veritas Portugal", address = "Av. da Liberdade 423",
            city = "Lisboa", country = "Portugal", principalPlaceOfBusiness = "Portugal", logo = "data:image/png;base64,iVBORw0KGgo=" });
        add.EnsureSuccessStatusCode();
        var firstId = JsonDocument.Parse(await add.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString();
        // bir hesap birden fazla doğrulayıcı kurumu tanımlayabilir (THETIS)
        (await c.PostAsJsonAsync("/api/config/verifiers", new { name = "VH Veritas Spain", address = "Gran Via 1",
            city = "Madrid", country = "Spain", principalPlaceOfBusiness = "Spain" })).EnsureSuccessStatusCode();
        var list = JsonDocument.Parse(await c.GetStringAsync("/api/config/verifiers")).RootElement.GetProperty("verifiers");
        Assert.Equal(2, list.GetArrayLength());
        Assert.Equal("VH Veritas Portugal", list[0].GetProperty("name").GetString());
        Assert.Equal("451", list[0].GetProperty("number").GetString());
        Assert.False(list[0].GetProperty("accredited").GetBoolean());
        (await c.PutAsJsonAsync($"/api/config/verifiers/{firstId}", new { number = "452", name = "VH Veritas Portugal", address = "Av. da Liberdade 423",
            city = "Lisboa", country = "Portugal", principalPlaceOfBusiness = "Portugal" })).EnsureSuccessStatusCode();
        list = JsonDocument.Parse(await c.GetStringAsync("/api/config/verifiers")).RootElement.GetProperty("verifiers");
        Assert.Equal("452", list[0].GetProperty("number").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await c.PutAsJsonAsync($"/api/config/verifiers/{Guid.NewGuid()}", new { name = "x", address = "x",
            city = "x", country = "x", principalPlaceOfBusiness = "x" })).StatusCode);
        var me2 = JsonDocument.Parse(await c.GetStringAsync("/api/auth/me")).RootElement;
        Assert.False(me2.GetProperty("detailsPending").GetBoolean());
        Assert.True(me2.GetProperty("accreditationPending").GetBoolean());
    }
}
