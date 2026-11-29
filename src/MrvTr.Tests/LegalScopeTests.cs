using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// THETIS yasal kapsam: gemi MRV/ETS ve FuelEU kapsamlarında farklı şirketlerde olabilir;
/// şirket yalnız üstlendiği kapsamın plan/raporlarına erişir.
/// </summary>
public class LegalScopeTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private async Task<HttpClient> Login(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    [Fact]
    public async Task Ship_can_have_different_companies_per_scope()
    {
        // company2 DANIEL A'yı yalnız Fuel EU filosundan çıkarır → MRV/ETS kapsamı company2'de kalır
        var c2 = await Login("digersirket");
        (await c2.PostAsJsonAsync("/api/fleet/ships/9238064/release", new { scope = "FuelEu" })).EnsureSuccessStatusCode();

        // company1 gemiyi yalnız Fuel EU kapsamında ekler
        var c1 = await Login("sirket");
        var look = JsonDocument.Parse(await c1.GetStringAsync("/api/fleet/ships/lookup/9238064")).RootElement;
        Assert.Equal("FuelEu", Assert.Single(look.GetProperty("freeScopes").EnumerateArray()).GetString());
        (await c1.PostAsJsonAsync("/api/fleet/ships", new { imo = "9238064", name = "DANIEL A", scopes = new[] { "FuelEu" } })).EnsureSuccessStatusCode();

        var fleet = JsonDocument.Parse(await c1.GetStringAsync("/api/fleet/ships")).RootElement;
        var ship = fleet.GetProperty("ships").EnumerateArray().Single(s => s.GetProperty("imo").GetString() == "9238064");
        Assert.Equal(["FuelEu"], ship.GetProperty("scopes").EnumerateArray().Select(x => x.GetString()));
        var holders = ship.GetProperty("scopeCompanies").EnumerateArray().ToList();
        Assert.Contains(holders, h => h.GetProperty("scope").GetString() == "MrvEts" && !h.GetProperty("mine").GetBoolean());
        Assert.Contains(holders, h => h.GetProperty("scope").GetString() == "FuelEu" && h.GetProperty("mine").GetBoolean());

        // company1: MRV raporu oluşturamaz, FuelEU raporu oluşturabilir
        var mrv = await c1.PostAsJsonAsync("/api/emission-reports", new { imo = "9238064", regime = "Mrv", period = 2026 });
        Assert.Equal(HttpStatusCode.NotFound, mrv.StatusCode);
        var feu = await c1.PostAsJsonAsync("/api/emission-reports", new { imo = "9238064", regime = "FuelEu", period = 2026 });
        Assert.Equal(HttpStatusCode.Created, feu.StatusCode);

        // Aynı kapsama ikinci şirket eklenemez
        var dup = await c2.PostAsJsonAsync("/api/fleet/ships", new { imo = "9238064", name = "DANIEL A", scopes = new[] { "FuelEu" } });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
    }
}
