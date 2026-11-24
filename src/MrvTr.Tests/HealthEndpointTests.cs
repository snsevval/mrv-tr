using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MrvTr.Tests;

/// <summary>
/// M0 kabul testi (API): uygulama ayağa kalkıyor ve /api/health 200 + "ok" dönüyor.
/// WebApplicationFactory tüm Program.cs boru hattını (DI, EF Core kaydı, controllers) gerçek biçimde kurar.
/// </summary>
public class HealthEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public HealthEndpointTests(WebApplicationFactory<Program> factory) => _factory = factory;

    [Fact]
    public async Task Health_returns_200_ok()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"status\":\"ok\"", body);
    }
}
