using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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

/// <summary>Hesaba bağlı doğrulayıcı kurumuna yapılan atama, hesabın kullanıcısına görünür (THETIS: bir kullanıcı birden fazla doğrulayıcı kurumu).</summary>
public class VerifierCompaniesTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Fact]
    public async Task Account_user_sees_ships_assigned_to_its_verifier_companies()
    {
        var c = factory.CreateClient();
        var reg = await c.PostAsJsonAsync("/api/registration", new
        {
            name = "Ana Costa", email = "ana.costa@verif.example", retypeEmail = "ana.costa@verif.example", registeringAs = "Verifier",
            telephone = "1", address = "a", city = "Porto", country = "Portugal", notRobot = true,
        });
        reg.EnsureSuccessStatusCode();
        var link = JsonDocument.Parse(await reg.Content.ReadAsStringAsync()).RootElement.GetProperty("activationLink").GetString()!;
        (await c.PostAsJsonAsync("/api/registration/activate", new { token = link[(link.LastIndexOf('/') + 1)..], username = "anacosta",
            password = "Deneme!123", retypePassword = "Deneme!123" })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = "anacosta", password = "Deneme!123" })).EnsureSuccessStatusCode();
        Assert.Equal(0, JsonDocument.Parse(await c.GetStringAsync("/api/ships")).RootElement.GetProperty("count").GetInt32());

        var add = await c.PostAsJsonAsync("/api/config/verifiers", new { name = "AC Verification North", address = "Rua 1", city = "Porto",
            country = "Portugal", principalPlaceOfBusiness = "Portugal" });
        add.EnsureSuccessStatusCode();
        var verifierId = Guid.Parse(JsonDocument.Parse(await add.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString()!);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MrvTr.Infrastructure.Persistence.MrvTrDbContext>();
            var ship = await db.Ships.OrderBy(s => s.Imo).FirstAsync();
            db.VerifierAssignments.Add(new MrvTr.Domain.VerifierAssignment
            {
                ShipId = ship.Id, VerifierId = verifierId, Regime = MrvTr.Domain.Regime.Mrv,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1),
            });
            await db.SaveChangesAsync();
        }

        var ships = JsonDocument.Parse(await c.GetStringAsync("/api/ships")).RootElement.GetProperty("ships");
        Assert.Equal(1, ships.GetArrayLength());
        Assert.Equal("AC Verification North", ships[0].GetProperty("assignments")[0].GetProperty("verifierName").GetString());
        var cfg = JsonDocument.Parse(await c.GetStringAsync("/api/config/verifiers")).RootElement.GetProperty("verifiers");
        Assert.Equal(1, cfg[0].GetProperty("shipsUnderAssessment").GetInt32());
    }
}
