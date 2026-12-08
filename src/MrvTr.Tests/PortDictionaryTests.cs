using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// Liman sözlüğü (UN/LOCODE) ve sunucuda hesaplanan sefer kategorisi: limanlar sözlükten seçilir, kategori limanların AEA üyeliğinden
/// hesaplanır (istemcinin kategorisine bakılmaz), rıhtımdaki yakıt varış limanına aittir, AEA dışı limanda liman kalışı girilmez.
/// </summary>
public class PortDictionaryTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Imo = "9308182";

    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    [Fact]
    public async Task Ports_are_searched_by_name_or_code_and_countries_carry_eea_membership()
    {
        var c = await LoginAsync("sirket");
        var byName = J(await c.GetStringAsync("/api/ports?q=rotter")).GetProperty("ports").EnumerateArray().ToList();
        Assert.Contains(byName, p => p.GetProperty("locode").GetString() == "NLRTM" && p.GetProperty("isEea").GetBoolean()
            && p.GetProperty("country").GetString() == "Netherlands");
        Assert.Equal("NLRTM", byName[0].GetProperty("locode").GetString());   // adın başı önce
        // aksansız arama ve ülke süzgeci
        var izmir = J(await c.GetStringAsync("/api/ports?q=izmir&country=TR")).GetProperty("ports")[0];
        Assert.Equal(("TRIZM", false), (izmir.GetProperty("locode").GetString(), izmir.GetProperty("isEea").GetBoolean()));
        Assert.Equal("Türkiye", izmir.GetProperty("country").GetString());
        Assert.Equal("GRPIR", J(await c.GetStringAsync("/api/ports?q=GR PIR")).GetProperty("ports")[0].GetProperty("locode").GetString());
        // Türkçe / yaygın ad
        Assert.Equal("GRPIR", J(await c.GetStringAsync("/api/ports?q=pire")).GetProperty("ports")[0].GetProperty("locode").GetString());
        Assert.Equal("BEANR", J(await c.GetStringAsync("/api/ports?q=Antwerp")).GetProperty("ports")[0].GetProperty("locode").GetString());
        Assert.Equal("Santos", J(await c.GetStringAsync("/api/ports/BRSSZ")).GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync("/api/ports/ZZZZZ")).StatusCode);
        var countries = J(await c.GetStringAsync("/api/ports/countries")).GetProperty("countries").EnumerateArray().ToList();
        Assert.Contains(countries, x => x.GetProperty("code").GetString() == "NO" && x.GetProperty("isEea").GetBoolean());
        Assert.Contains(countries, x => x.GetProperty("code").GetString() == "GB" && !x.GetProperty("isEea").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/ports?q=rot")).StatusCode);
    }

    private static object Voyage(string dep, string arr, string date, params (string Fuel, decimal Mass, string Category)[] fuels) => new
    {
        departurePort = dep, arrivalPort = arr, departureDate = date, arrivalDate = date, distanceNm = 100, seaHours = 10, etsYear = 0, iceClass = false,
        fuels = fuels.Select(f => new { fuelKey = f.Fuel, mass = f.Mass, category = f.Category }).ToArray(),
    };

    [Fact]
    public async Task The_category_is_computed_on_the_server_from_the_ports()
    {
        var c = await LoginAsync("sirket");
        async Task<JsonElement> Record(object body)
        {
            var r = await c.PostAsJsonAsync($"/api/fleet/ships/{Imo}/voyages", body);
            Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
            var id = J(await r.Content.ReadAsStringAsync()).GetProperty("id").GetString();
            return J(await c.GetStringAsync($"/api/fleet/ships/{Imo}/voyages")).GetProperty("voyages").EnumerateArray()
                .Single(v => v.GetProperty("id").GetString() == id);
        }
        // yakıt satırlarının sırası korunmaz: yakıta göre (deniz HFO, rıhtım MDO)
        string Category(JsonElement v, string fuel = "HFO") => v.GetProperty("fuels").EnumerateArray()
            .First(f => f.GetProperty("fuelKey").GetString() == fuel).GetProperty("category").GetString()!;

        // istemci ne yazarsa yazsın: limanlar belirler
        Assert.Equal("non-EU→EU", Category(await Record(Voyage("BRSSZ", "NLRTM", "2015-01-05", ("HFO", 10, "EU–EU")))));
        Assert.Equal("EU–EU", Category(await Record(Voyage("GRPIR", "Rotterdam (NLRTM)", "2015-01-06", ("HFO", 10, "Out of scope")))));
        Assert.Equal("EU→non-EU", Category(await Record(Voyage("nl rtm", "Mersin", "2015-01-07", ("HFO", 10, "")))));
        Assert.Equal("EU–EU", Category(await Record(Voyage("Pire", "Cenova", "2015-01-12", ("HFO", 10, "")))));   // Türkçe adlar
        var outside = await Record(Voyage("TRIST", "EGPSD", "2015-01-08", ("HFO", 10, "EU–EU")));
        Assert.Equal(("TRIST", "Istanbul"), (outside.GetProperty("departurePort").GetString(), outside.GetProperty("departurePortName").GetString()));
        Assert.Equal("Out of scope", Category(outside));
        // rıhtımda yakılan satır varış limanına aittir: AEA limanında "Within port", dışında kapsam dışı
        var berthIn = await Record(Voyage("BRSSZ", "NLRTM", "2015-01-09", ("HFO", 10, "x"), ("MDO", 2, "Within port")));
        Assert.Equal(("non-EU→EU", "Within port"), (Category(berthIn), Category(berthIn, "MDO")));
        var berthOut = await Record(Voyage("NLRTM", "TRMER", "2015-01-10", ("HFO", 10, "x"), ("MDO", 2, "Within port")));
        Assert.Equal(("EU→non-EU", "Out of scope"), (Category(berthOut), Category(berthOut, "MDO")));

        // sözlükte olmayan ya da birden çok limana ait ad
        async Task<string> Rejected(object body)
        {
            var r = await c.PostAsJsonAsync($"/api/fleet/ships/{Imo}/voyages", body);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
            return J(await r.Content.ReadAsStringAsync()).GetProperty("message").GetString()!;
        }
        Assert.Contains("is not in the port list", await Rejected(Voyage("Atlantis", "NLRTM", "2015-01-11", ("HFO", 1, ""))));
        Assert.Contains("NLRTM, USRAJ", await Rejected(Voyage("BRSSZ", "Rotterdam", "2015-01-11", ("HFO", 1, ""))));

        // liman kalışı: AEA limanında kabul (aynı adlı limanlar ülkeyle ayrılır), AEA dışında reddedilir
        object Stay(string port, string? country) => new
        {
            departurePort = port, arrivalPort = port, departureDate = "2015-02-02", arrivalDate = "2015-02-01", etsYear = 0, iceClass = false,
            portStay = true, portActivity = "At berth", portCountry = country, fuels = new[] { new { fuelKey = "MDO", mass = 1m, category = (string?)null } },
        };
        var stay = await c.PostAsJsonAsync($"/api/fleet/ships/{Imo}/voyages", Stay("Rotterdam", "NL"));
        Assert.True(stay.StatusCode == HttpStatusCode.Created, await stay.Content.ReadAsStringAsync());
        var stored = J(await c.GetStringAsync($"/api/fleet/ships/{Imo}/voyages")).GetProperty("voyages").EnumerateArray()
            .Single(v => v.GetProperty("departureDate").GetString() == "2015-02-02");
        Assert.Equal(("NLRTM", "NL", "Within port"), (stored.GetProperty("arrivalPort").GetString(), stored.GetProperty("portCountry").GetString(), Category(stored, "MDO")));
        Assert.Contains("outside the EEA", await Rejected(Stay("TRMER", null)));
    }
}
