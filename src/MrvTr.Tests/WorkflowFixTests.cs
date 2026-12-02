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

    /// <summary>B22: yeni şirketin devir tarihi önceki şirketin sorumluluk dönemiyle çakışamaz.</summary>
    [Fact]
    public async Task B22_takeover_date_cannot_overlap_previous_company_period()
    {
        var sirket = await LoginAsync("sirket");
        var diger = await LoginAsync("digersirket");
        (await sirket.PostAsJsonAsync("/api/fleet/ships/9127459/release", new { })).EnsureSuccessStatusCode();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        object Reg(DateOnly d) => new { imo = "9127459", name = "ALLEGRI", shipType = "Container ship", flag = "Malta", effectiveDate = d.ToString("yyyy-MM-dd") };
        var overlap = await diger.PostAsJsonAsync("/api/fleet/ships", Reg(new DateOnly(today.Year, 1, 1)));
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);
        Assert.Contains("overlaps", J(await overlap.Content.ReadAsStringAsync()).GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.Created, (await diger.PostAsJsonAsync("/api/fleet/ships", Reg(today))).StatusCode);
    }

    /// <summary>H41: revizyon açılınca eski DoC geçerliliğini yitirir; yeniden doğrulamada yeni VR/DoC geçerli olur.</summary>
    [Fact]
    public async Task H41_old_doc_is_invalid_after_revision_and_reverification()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2025 });
        Assert.True(create.IsSuccessStatusCode, await create.Content.ReadAsStringAsync());
        var id = J(await create.Content.ReadAsStringAsync()).GetProperty("id").GetString()!;
        var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        async Task Verify()
        {
            (await Tr(sirket, id, "Gonder")).EnsureSuccessStatusCode();
            (await Tr(dogrulayici, id, "Dogrula")).EnsureSuccessStatusCode();
            (await dogrulayici.PostAsJsonAsync($"/api/emission-reports/{id}/verification-reports", new
            {
                mpNotInThetis = true, vrDate = today, vrSignatory = "Doğrulayıcı Yöneticisi", docIssueDate = today,
                verificationStatement = "Free from material misstatements.",
            })).EnsureSuccessStatusCode();
        }
        string?[] Docs(JsonElement r) => r.GetProperty("versions").EnumerateArray().OrderBy(v => v.GetProperty("version").GetInt32())
            .Select(v => v.GetProperty("docStatus").GetString()).ToArray();
        string? ListDoc() => J(sirket.GetStringAsync("/api/emission-reports").Result).GetProperty("reports").EnumerateArray()
            .First(r => r.GetProperty("id").GetString() == id).GetProperty("docStatus").GetString();

        await Verify();
        Assert.Equal(new[] { "Valid" }, Docs(J(await sirket.GetStringAsync($"/api/emission-reports/{id}/verification-reports"))));
        (await Tr(sirket, id, "IdareyeSun")).EnsureSuccessStatusCode();
        (await Tr(sirket, id, "YenidenDuzenle")).EnsureSuccessStatusCode();
        Assert.Equal(new[] { "Invalid" }, Docs(J(await sirket.GetStringAsync($"/api/emission-reports/{id}/verification-reports"))));
        Assert.Equal("Invalid", ListDoc());

        await Verify();
        Assert.Equal(new[] { "Invalid", "Valid" }, Docs(J(await sirket.GetStringAsync($"/api/emission-reports/{id}/verification-reports"))));
        Assert.Equal("Valid", ListDoc());
    }
}
