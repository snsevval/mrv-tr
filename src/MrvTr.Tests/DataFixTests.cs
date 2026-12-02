using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>Birleşik test raporu (2026-12-02) resmî emisyon verisi bulgularının regresyon testleri.</summary>
public class DataFixTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    private static object ManualRow(string category, decimal mass) => new
    {
        fuelKey = "HFO", mass, machine = "Not applicable", category, report = "Fuel Consumption",
        sourceType = "Main engine", sourceName = "ME1", diff = (string?)null,
    };

    private static async Task SaveAnnual(HttpClient c, string imo, int period, params object[] rows)
    {
        var r = await c.PostAsJsonAsync($"/api/fleet/ships/{imo}/annual-emissions", new
        {
            period, fromDate = $"{period}-01-01", toDate = $"{period}-12-31", partial = false, discriminateIce = false,
            sourceIds = Array.Empty<Guid>(), manualRows = rows,
        });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
    }

    private static async Task<decimal> ReportTotal(HttpClient c, string imo, int period)
    {
        var r = await c.PostAsJsonAsync("/api/emission-reports", new { imo, regime = "Mrv", period, fromAnnual = true });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return J(await r.Content.ReadAsStringAsync()).GetProperty("total").GetDecimal();
    }

    /// <summary>H59: "Out of scope" satırı resmî MRV toplamına eklenmez.</summary>
    [Fact]
    public async Task H59_out_of_scope_rows_are_not_added_to_mrv_total()
    {
        var sirket = await LoginAsync("sirket");
        await SaveAnnual(sirket, "9126742", 2019, ManualRow("EU–EU", 10));
        var inScopeOnly = await ReportTotal(sirket, "9126742", 2019);
        Assert.True(inScopeOnly > 0);

        await SaveAnnual(sirket, "9127459", 2019, ManualRow("EU–EU", 10), ManualRow("Out of scope", 100));
        Assert.Equal(inScopeOnly, await ReportTotal(sirket, "9127459", 2019));
    }
}
