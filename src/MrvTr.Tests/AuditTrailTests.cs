using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>Genel denetim izi: her değişiklik kim / ne zaman / hangi istek / eski-yeni değerle kaydedilir; hassas alanlar maskelenir.</summary>
public class AuditTrailTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private async Task<HttpClient> LoginAsync(string user)
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return client;
    }

    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    [Fact]
    public async Task Change_is_recorded_with_who_when_request_and_old_new_values()
    {
        var sirket = await LoginAsync("sirket");
        object Company(string name) => new
        {
            nature = "ISM Company", number = "1", name, address = "a", city = "b", country = "Türkiye", ppb = "x",
            contact = new { name = "x", phone = "2120000000", email = "x@example.com" },
        };
        var created = J(await (await sirket.PostAsJsonAsync("/api/config/companies", Company("Eski Ad"))).Content.ReadAsStringAsync());
        var update = await sirket.PutAsJsonAsync($"/api/config/companies/{created.GetProperty("id").GetString()}", Company("Yeni Ad"));
        update.EnsureSuccessStatusCode();
        var requestId = update.Headers.GetValues("X-Request-Id").Single();

        var sistem = await LoginAsync("sistem");
        var audit = J(await sistem.GetStringAsync($"/api/admin/audit?entityType=ConfigCompany&requestId={requestId}"));

        var entry = Assert.Single(audit.GetProperty("entries").EnumerateArray());
        Assert.Equal("Modified", entry.GetProperty("action").GetString());
        Assert.False(string.IsNullOrEmpty(entry.GetProperty("userId").GetString()));
        Assert.Equal("sirket", entry.GetProperty("userName").GetString());
        var name = entry.GetProperty("changes").GetProperty("Name");
        Assert.Equal("Eski Ad", name.GetProperty("old").GetString());
        Assert.Equal("Yeni Ad", name.GetProperty("new").GetString());
    }

    [Fact]
    public async Task Password_and_security_stamp_are_never_written_to_the_audit_trail()
    {
        var client = await LoginAsync("digersirket");
        var change = await client.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = DbSeeder.DefaultPassword, newPassword = "Yeni!Parola123", retypePassword = "Yeni!Parola123" });
        Assert.True(change.IsSuccessStatusCode, await change.Content.ReadAsStringAsync());
        var requestId = change.Headers.GetValues("X-Request-Id").Single();

        var sistem = await LoginAsync("sistem");
        var raw = await sistem.GetStringAsync($"/api/admin/audit?entityType=ApplicationUser&requestId={requestId}");

        var entry = Assert.Single(J(raw).GetProperty("entries").EnumerateArray());   // parola değişikliği izde
        Assert.Equal("digersirket", entry.GetProperty("userName").GetString());
        var changes = entry.GetProperty("changes");
        Assert.Equal("***", changes.GetProperty("PasswordHash").GetProperty("old").GetString());
        Assert.Equal("***", changes.GetProperty("PasswordHash").GetProperty("new").GetString());
        Assert.Equal("***", changes.GetProperty("SecurityStamp").GetProperty("new").GetString());
        Assert.DoesNotContain("AQAAAA", raw);   // ASP.NET Identity parola özetinin başlangıcı hiçbir yerde görünmez
    }

    [Fact]
    public async Task Deleted_emission_report_appears_in_the_audit_trail()
    {
        var sirket = await LoginAsync("sirket");
        var created = J(await (await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2018 })).Content.ReadAsStringAsync());
        var id = created.GetProperty("id").GetString();
        Assert.Equal(HttpStatusCode.NoContent, (await sirket.DeleteAsync($"/api/emission-reports/{id}")).StatusCode);

        var audit = J(await (await LoginAsync("sistem")).GetStringAsync($"/api/admin/audit?entityType=EmissionReport&entityId={id}"));

        var deleted = Assert.Single(audit.GetProperty("entries").EnumerateArray(), e => e.GetProperty("action").GetString() == "Deleted");
        Assert.Equal("sirket", deleted.GetProperty("userName").GetString());
        Assert.Equal(2018, deleted.GetProperty("changes").GetProperty("Period").GetProperty("old").GetInt32());
    }

    [Fact]
    public async Task Only_the_system_administrator_can_read_the_audit_trail()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await (await LoginAsync("sirket")).GetAsync("/api/admin/audit")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await LoginAsync("sistem")).GetAsync("/api/admin/audit")).StatusCode);
    }
}
