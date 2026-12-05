using System.Net.Http.Json;
using System.Text.Json;

namespace MrvTr.Tests;

/// <summary>
/// THETIS Add ship (7.0.1): önizlemede kapsam bazında sahip şirket + nitelik; "Report ship in wrong company" sahibine e-posta,
/// "Notify me" ile gemi bırakılınca talep edene e-posta.
/// </summary>
public class AddShipTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    private async Task<HttpClient> Login(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = "Deneme!123" })).EnsureSuccessStatusCode();
        return c;
    }

    [Fact]
    public async Task Wrong_company_report_emails_the_holder_and_release_notifies_the_requester()
    {
        var holder = await Login("sirket");
        (await holder.PostAsJsonAsync("/api/fleet/ships", new
        {
            imo = "9999991", name = "SHIPEX NO1", shipType = "Chemical tanker", flag = "Malta", effectiveDate = "2026-01-01",
            scopes = new[] { "FuelEu" }, nature = "ISM Company, Shipowner",
        })).EnsureSuccessStatusCode();

        var other = await Login("digersirket");
        var look = J(await other.GetStringAsync("/api/fleet/ships/lookup/9999991"));
        Assert.Equal(["MrvEts"], look.GetProperty("freeScopes").EnumerateArray().Select(x => x.GetString()).ToArray());
        var claim = look.GetProperty("claims").EnumerateArray().Single();
        Assert.Equal("FuelEu", claim.GetProperty("scope").GetString());
        Assert.Equal("ISM Company, Shipowner", claim.GetProperty("nature").GetString());

        (await other.PostAsJsonAsync("/api/fleet/ships/9999991/wrong-company", new { scopes = new[] { "FuelEu" }, notify = true })).EnsureSuccessStatusCode();
        Assert.Contains(factory.Mail!.Sent, m => m.To == "sirket@mrv.local"
            && m.Subject == "[MRV-TR] SHIPEX NO1 (IMO 9999991) gemisi Fuel EU kapsamında yanlış şirkette kayıtlı olarak bildirildi");

        (await holder.PostAsJsonAsync("/api/fleet/ships/9999991/release", new { scope = "FuelEu" })).EnsureSuccessStatusCode();
        Assert.Contains(factory.Mail!.Sent, m => m.To == "digersirket@mrv.local"
            && m.Subject == "[MRV-TR] SHIPEX NO1 (IMO 9999991) gemisi Fuel EU kapsamında mevcut şirketten bırakıldı");
        Assert.Equal(2, J(await other.GetStringAsync("/api/fleet/ships/lookup/9999991")).GetProperty("freeScopes").GetArrayLength());
    }

    [Fact]
    public async Task Ship_particulars_are_saved_by_the_responsible_company_only()
    {
        var holder = await Login("sirket");
        var body = new
        {
            name = "ALLEGRI", shipType = "Bulk carrier", flag = "Malta",
            particulars = new { ship = new { ice = "No Ice Class", gt = "77113" }, owner = new { name = "AFTG Global Trading", address = "Rua dos Amores 345" } },
        };
        // zorunlu: Owner name / address
        var bad = await holder.PutAsJsonAsync("/api/fleet/ships/9127459/particulars", new { name = "ALLEGRI", shipType = "Bulk carrier", flag = "Malta",
            particulars = new { ship = new { ice = "No Ice Class" }, owner = new { name = "" } } });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, bad.StatusCode);
        // başka şirket güncelleyemez
        var other = await Login("digersirket");
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await other.PutAsJsonAsync("/api/fleet/ships/9127459/particulars", body)).StatusCode);

        (await holder.PutAsJsonAsync("/api/fleet/ships/9127459/particulars", body)).EnsureSuccessStatusCode();
        var ship = J(await holder.GetStringAsync("/api/fleet/ships")).GetProperty("ships").EnumerateArray().First(x => x.GetProperty("imo").GetString() == "9127459");
        Assert.Equal("Bulk carrier", ship.GetProperty("shipType").GetString());
        var part = J(ship.GetProperty("particulars").GetString()!);
        Assert.Equal("AFTG Global Trading", part.GetProperty("owner").GetProperty("name").GetString());
    }
}
