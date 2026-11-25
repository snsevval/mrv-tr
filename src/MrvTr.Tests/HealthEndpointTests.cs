using System.Net;

namespace MrvTr.Tests;

/// <summary>
/// M0 kabul testi (API): uygulama ayağa kalkıyor ve /api/health 200 + "ok" dönüyor.
/// İzole Testcontainers PostgreSQL üzerinde koşar (dev DB'ye / host port-forward'a bağımlı DEĞİL),
/// tüm Program.cs boru hattını (DI, EF Core kaydı, göç, controllers) gerçek biçimde kurar.
/// </summary>
public class HealthEndpointTests : IClassFixture<PostgresApiFactory>
{
    private readonly PostgresApiFactory _factory;

    public HealthEndpointTests(PostgresApiFactory factory) => _factory = factory;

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
