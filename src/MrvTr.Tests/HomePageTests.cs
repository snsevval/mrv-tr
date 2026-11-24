using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MrvTr.Tests;

/// <summary>
/// M0 kabul testi: uygulama ayağa kalkıyor ve ana sayfa MRV-TR markasıyla 200 dönüyor.
/// WebApplicationFactory tüm Program.cs boru hattını (DI, EF Core kaydı, MVC) gerçek biçimde kurar.
/// </summary>
public class HomePageTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public HomePageTests(WebApplicationFactory<Program> factory) => _factory = factory;

    [Fact]
    public async Task Home_returns_200_and_shows_brand()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("MRV-TR", html);
    }
}
