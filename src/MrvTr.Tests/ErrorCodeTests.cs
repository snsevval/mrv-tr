using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>Her hata yanıtında sabit bir kod: servis hatası, controller'ın kendi hatası, gövdesiz hata, ASP.NET doğrulama yanıtı.</summary>
public class ErrorCodeTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    private static async Task<(HttpStatusCode Status, JsonElement Body)> Read(HttpResponseMessage r) =>
        (r.StatusCode, JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement);

    [Fact]
    public async Task Every_error_response_carries_a_stable_code()
    {
        // gövdesiz hata: oturumsuz istek, bilinmeyen adres
        var anonymous = factory.CreateClient();
        var (status, body) = await Read(await anonymous.GetAsync("/api/ships"));
        Assert.Equal((HttpStatusCode.Unauthorized, "unauthorized"), (status, body.GetProperty("code").GetString()));
        var sirket = await LoginAsync("sirket");
        (status, body) = await Read(await sirket.GetAsync("/api/no-such-endpoint"));
        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (status, body.GetProperty("code").GetString()));

        // servis hatası: görünmeyen gemi (mesaj + kod)
        (status, body) = await Read(await sirket.GetAsync("/api/fleet/ships/0000000/voyages"));
        Assert.Equal(HttpStatusCode.NotFound, status);
        Assert.Equal("not_found", body.GetProperty("code").GetString());

        // servis hatası: geçersiz girdi
        (status, body) = await Read(await anonymous.PostAsJsonAsync("/api/registration", new { }));
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "invalid"), (status, body.GetProperty("code").GetString()));
        Assert.StartsWith("Please fill in the mandatory fields", body.GetProperty("message").GetString());

        // controller'ın kendi döndürdüğü hata: mesajı korunur, kod eklenir
        (status, body) = await Read(await sirket.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = "", newPassword = "" }));
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "invalid"), (status, body.GetProperty("code").GetString()));
        Assert.Equal("Please fill in the mandatory fields.", body.GetProperty("message").GetString());

        // ASP.NET'in doğrulama yanıtı (bozuk JSON): alan hataları korunur, kod eklenir
        var broken = new StringContent("{ \"imo\": ", System.Text.Encoding.UTF8, "application/json");
        (status, body) = await Read(await sirket.PostAsync("/api/emission-reports", broken));
        Assert.Equal((HttpStatusCode.BadRequest, "bad_request"), (status, body.GetProperty("code").GetString()));
        Assert.True(body.TryGetProperty("errors", out _));

        // yetkisiz işlem
        (status, body) = await Read(await sirket.GetAsync("/api/admin/users"));
        Assert.Equal((HttpStatusCode.Forbidden, "forbidden"), (status, body.GetProperty("code").GetString()));
    }
}
