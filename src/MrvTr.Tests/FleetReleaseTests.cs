using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>THETIS "Confirm removing ship": filodan çıkan gemi "In Fleet = No" ile görüntülenmeye devam eder.</summary>
public class FleetReleaseTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Fact]
    public async Task Released_ship_moves_to_former_ships()
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = "sirket", password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/fleet/ships/9308182/release", new { })).EnsureSuccessStatusCode();

        var fleet = JsonDocument.Parse(await c.GetStringAsync("/api/fleet/ships")).RootElement;
        Assert.DoesNotContain(fleet.GetProperty("ships").EnumerateArray(), s => s.GetProperty("imo").GetString() == "9308182");
        Assert.Contains(fleet.GetProperty("formerShips").EnumerateArray(), s => s.GetProperty("imo").GetString() == "9308182");
    }
}
