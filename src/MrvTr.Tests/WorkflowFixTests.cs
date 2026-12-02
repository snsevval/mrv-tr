using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>Birleşik test raporu (2026-12-02) iş akışı bulgularının regresyon testleri.</summary>
public class WorkflowFixTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    private static Task<HttpResponseMessage> Tr(HttpClient c, string id, string trigger) =>
        c.PostAsJsonAsync($"/api/emission-reports/{id}/transition", new { trigger });

    /// <summary>B17: gemiyi bırakan şirket, sorumlu olduğu dönemin raporunu tamamlar; o dönemin doğrulayıcısı doğrular.</summary>
    [Fact]
    public async Task B17_company_that_released_ship_can_complete_its_partial_report()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9308182", regime = "Mrv", period = DateTime.UtcNow.Year });
        Assert.True(create.IsSuccessStatusCode, await create.Content.ReadAsStringAsync());
        var id = J(await create.Content.ReadAsStringAsync()).GetProperty("id").GetString()!;

        (await sirket.PostAsJsonAsync("/api/fleet/ships/9308182/release", new { })).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.OK, (await sirket.GetAsync($"/api/emission-reports/{id}")).StatusCode);
        var sent = await Tr(sirket, id, "Gonder");
        Assert.True(sent.IsSuccessStatusCode, await sent.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await dogrulayici.GetAsync($"/api/emission-reports/{id}")).StatusCode);
        var ok = await Tr(dogrulayici, id, "Dogrula");
        Assert.True(ok.IsSuccessStatusCode, await ok.Content.ReadAsStringAsync());
        var sub = await Tr(sirket, id, "IdareyeSun");
        Assert.True(sub.IsSuccessStatusCode, await sub.Content.ReadAsStringAsync());

        // başka şirket yine erişemez
        Assert.Equal(HttpStatusCode.NotFound, (await Tr(await LoginAsync("digersirket"), id, "YenidenDuzenle")).StatusCode);
    }
}
