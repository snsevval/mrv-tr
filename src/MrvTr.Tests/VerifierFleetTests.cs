using System.Net.Http.Json;
using System.Text.Json;

namespace MrvTr.Tests;

/// <summary>THETIS doğrulayıcı My Fleet: filoyu şirketler kurar — yalnız atandığı gemiler, atanan kapsam + kapsamı üstlenen şirket.</summary>
public class VerifierFleetTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Fact]
    public async Task Verifier_sees_assigned_ships_with_scope_and_company()
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = "dogrulayici", password = "Deneme!123" })).EnsureSuccessStatusCode();
        var root = JsonDocument.Parse(await c.GetStringAsync("/api/ships")).RootElement;
        var ships = root.GetProperty("ships").EnumerateArray().ToList();
        Assert.NotEmpty(ships);
        foreach (var s in ships)
        {
            var scopes = s.GetProperty("scopes").EnumerateArray().Select(x => x.GetString()).ToList();
            Assert.NotEmpty(scopes);
            var cos = s.GetProperty("scopeCompanies").EnumerateArray().ToList();
            Assert.All(cos, x => Assert.Contains(x.GetProperty("scope").GetString(), scopes));
            Assert.Contains(cos, x => !string.IsNullOrEmpty(x.GetProperty("company").GetString()));
        }
    }
}
