using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Api.Hosting;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// Eşzamanlı düzenleme koruması (ETag / If-Match): Ayşe ile Mehmet aynı raporu açtı; Ayşe kaydetti; Mehmet eski sürüm
/// üzerinden kaydetmeye çalışırsa reddedilir ve Ayşe'nin değişikliği kaybolmaz.
/// </summary>
public class ConcurrencyTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private async Task<HttpClient> LoginAsync(string user)
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return client;
    }

    private static HttpRequestMessage Put(string url, object body, string? ifMatch)
    {
        var req = new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(body) };
        if (ifMatch is not null) req.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        return req;
    }

    private static string ETag(HttpResponseMessage r) => r.Headers.ETag?.Tag ?? throw new Xunit.Sdk.XunitException("ETag yok");

    [Fact]
    public async Task Stale_report_edit_is_rejected_and_the_other_users_change_survives()
    {
        var ayse = await LoginAsync("sirket");
        var mehmet = await LoginAsync("sirket");
        var created = await ayse.PostAsJsonAsync("/api/emission-reports", new { imo = "9308182", regime = "Mrv", period = 2019 });
        var id = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString();
        var url = $"/api/emission-reports/{id}/content";

        // ikisi de aynı sürümü açar
        var opened = ETag(await ayse.GetAsync($"/api/emission-reports/{id}"));
        Assert.Equal(opened, ETag(await mehmet.GetAsync($"/api/emission-reports/{id}")));

        // Ayşe kaydeder → yeni sürüm
        var saved = await ayse.SendAsync(Put(url, new { note = "Ayşe" }, opened));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.NotEqual(opened, ETag(saved));

        // Mehmet eski sürüm üzerinden kaydetmeye çalışır → 412, Ayşe'nin değişikliği yerinde
        var stale = await mehmet.SendAsync(Put(url, new { note = "Mehmet" }, opened));
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        var staleBody = JsonDocument.Parse(await stale.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(Concurrency.ChangedMessage, staleBody.GetProperty("message").GetString());
        Assert.Equal("stale_version", staleBody.GetProperty("code").GetString());
        var content = JsonDocument.Parse(await ayse.GetStringAsync($"/api/emission-reports/{id}")).RootElement.GetProperty("content");
        Assert.Equal("Ayşe", content.GetProperty("note").GetString());

        // Mehmet yeniler (güncel sürüm) ve kaydeder → kabul
        var fresh = ETag(await mehmet.GetAsync($"/api/emission-reports/{id}"));
        Assert.Equal(HttpStatusCode.OK, (await mehmet.SendAsync(Put(url, new { note = "Mehmet" }, fresh))).StatusCode);
    }

    [Fact]
    public async Task Request_without_version_is_not_checked()
    {
        var client = await LoginAsync("sirket");
        var created = await client.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2019 });
        var id = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString();

        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Put($"/api/emission-reports/{id}/content", new { a = 1 }, null))).StatusCode);
    }

    [Fact]
    public async Task Stale_plan_section_edit_is_rejected()
    {
        var client = await LoginAsync("sirket");
        var created = await client.PostAsJsonAsync("/api/monitoring-plans", new { imo = "9126742", regime = "Mrv", title = "Eşzamanlılık" });
        var id = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString();
        var opened = ETag(await client.GetAsync($"/api/monitoring-plans/{id}"));
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(Put($"/api/monitoring-plans/{id}/sections/company", new { name = "A" }, opened))).StatusCode);

        var stale = await client.SendAsync(Put($"/api/monitoring-plans/{id}/sections/company", new { name = "B" }, opened));

        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
    }

    [Fact]
    public async Task Someone_who_cannot_see_the_record_learns_nothing_from_the_version_check()
    {
        var owner = await LoginAsync("sirket");
        var created = await owner.PostAsJsonAsync("/api/emission-reports", new { imo = "9127459", regime = "Mrv", period = 2019 });
        var id = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString();

        var other = await LoginAsync("digersirket");
        var attempt = await other.SendAsync(Put($"/api/emission-reports/{id}/content", new { a = 1 }, "\"0\""));

        Assert.Equal(HttpStatusCode.NotFound, attempt.StatusCode);   // 412 olsaydı raporun varlığı sızardı
        Assert.False(attempt.Headers.Contains("ETag"));
    }
}
