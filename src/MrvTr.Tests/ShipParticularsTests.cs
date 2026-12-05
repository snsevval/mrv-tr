using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Application.Fleet;
using MrvTr.Domain;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// Gemi künyesi sütunlarda (KK-011): sunucu sayıları ve uzunlukları doğrular, tonaj sorgulanabilir; arayüzün okuduğu
/// <c>particulars</c> metni eskisiyle aynı biçimde kalır.
/// </summary>
public class ShipParticularsTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Imo = "9126742";

    private async Task<HttpClient> LoginAsync()
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = "sirket", password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    private static object Body(object ship, object? owner = null) => new
    {
        name = "ROZA A", shipType = "Container ship", flag = "Türkiye",
        particulars = new { ship, owner = owner ?? new { name = "Örnek Armatörlük A.Ş.", address = "Kadıköy" } },
    };

    [Fact]
    public async Task Saved_particulars_are_stored_in_columns_and_returned_in_the_same_shape()
    {
        var client = await LoginAsync();
        var save = await client.PutAsJsonAsync($"/api/fleet/ships/{Imo}/particulars", Body(
            new { ice = "IA", gt = "12000", dwt = "15000.5", registry = "İstanbul", classSoc = "Türk Loydu", effType = "EEDI", effValue = "5.12", other = "çift dip" },
            new { number = "1234567", name = "Örnek Armatörlük A.Ş.", address = "Kadıköy", city = "İstanbul", country = "Türkiye" }));
        Assert.True(save.IsSuccessStatusCode, await save.Content.ReadAsStringAsync());

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MrvTrDbContext>();
            var ship = await db.Ships.SingleAsync(s => s.Imo == Imo);
            Assert.Equal(12000m, ship.GrossTonnage);
            Assert.Equal(15000.5m, ship.Deadweight);
            Assert.Equal("IA", ship.IceClass);
            Assert.Equal("EEDI", ship.TechnicalEfficiencyType);
            Assert.Equal(5.12m, ship.TechnicalEfficiencyValue);
            Assert.Equal("Örnek Armatörlük A.Ş.", ship.OwnerName);
            Assert.True(await db.Ships.AnyAsync(s => s.Imo == Imo && s.GrossTonnage >= 5000));   // kapsam eşiği sorgulanabilir
        }

        // Arayüzün okuduğu biçim: metin değerler, sayılar sondaki sıfırlar olmadan (gemi sayfası ↔ İP karşılaştırması bozulmasın)
        var fleet = JsonDocument.Parse(await client.GetStringAsync("/api/fleet/ships")).RootElement;
        var row = fleet.GetProperty("ships").EnumerateArray().Single(s => s.GetProperty("imo").GetString() == Imo);
        var p = JsonDocument.Parse(row.GetProperty("particulars").GetString()!).RootElement;
        var ship2 = p.GetProperty("ship");
        Assert.Equal("12000", ship2.GetProperty("gt").GetString());
        Assert.Equal("15000.5", ship2.GetProperty("dwt").GetString());
        Assert.Equal("EEDI (5.12 gCO₂/t·nm)", ship2.GetProperty("eff").GetString());
        Assert.Equal("İstanbul", ship2.GetProperty("registry").GetString());
        Assert.Equal("", ship2.GetProperty("home").GetString());
        Assert.Equal("ROZA A", ship2.GetProperty("name").GetString());
        Assert.Equal("Türkiye", p.GetProperty("owner").GetProperty("country").GetString());
    }

    [Theory]
    [InlineData("gt", "about 5000", "Gross tonnage must be a number of 0 or more.")]
    [InlineData("gt", "-1", "Gross tonnage must be a number of 0 or more.")]
    [InlineData("dwt", "99999999999", "Deadweight must be a number of 0 or more.")]
    [InlineData("effValue", "x", "Technical efficiency value must be a number of 0 or more.")]
    [InlineData("effType", "CII", "Technical efficiency type must be EIV, EEDI or EEXI.")]
    public async Task Invalid_values_are_rejected_and_nothing_is_saved(string key, string value, string message)
    {
        async Task<(string, string?, decimal?)> Stored()
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var s = await scope.ServiceProvider.GetRequiredService<MrvTrDbContext>().Ships.AsNoTracking().SingleAsync(x => x.Imo == Imo);
            return (s.ShipType ?? "", s.IceClass, s.GrossTonnage);
        }
        var before = await Stored();
        var client = await LoginAsync();
        var ship = new Dictionary<string, string> { ["ice"] = "Changed", [key] = value };
        var response = await client.PutAsJsonAsync($"/api/fleet/ships/{Imo}/particulars", new
        {
            name = "ROZA A", shipType = "Changed type", flag = "Türkiye",
            particulars = new { ship, owner = new { name = "Örnek Armatörlük A.Ş.", address = "Kadıköy" } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(message, JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("message").GetString());
        Assert.Equal(before, await Stored());   // ne künye ne gemi tipi değişti
    }

    [Fact]
    public async Task Too_long_owner_field_is_rejected()
    {
        var client = await LoginAsync();
        var response = await client.PutAsJsonAsync($"/api/fleet/ships/{Imo}/particulars",
            Body(new { ice = "IA" }, new { name = new string('a', 201), address = "Kadıköy" }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public void Ship_without_particulars_has_no_particulars_text()
    {
        Assert.Null(ShipParticulars.ToJson(new Ship { Imo = "1", Name = "A" }));
        Assert.NotNull(ShipParticulars.ToJson(new Ship { Imo = "1", Name = "A", IceClass = "IA" }));
    }
}
