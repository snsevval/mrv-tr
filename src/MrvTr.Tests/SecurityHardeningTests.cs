using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using MrvTr.Api.Hosting;

namespace MrvTr.Tests;

/// <summary>
/// Sağlamlaştırma 3-6: sağlık kontrolü, istek sınırlama, güvenlik başlıkları, canlı ortam korumaları.
/// </summary>
public class SecurityHardeningTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    // ---------- sağlık kontrolü ----------

    [Fact]
    public async Task Readiness_checks_the_database()
    {
        var response = await factory.CreateClient().GetAsync("/api/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Healthy", body.RootElement.GetProperty("status").GetString());
        Assert.Equal("Healthy", body.RootElement.GetProperty("checks").GetProperty("database").GetString());
    }

    [Fact]
    public async Task Liveness_and_legacy_health_endpoints_respond()
    {
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health")).StatusCode);
    }

    // ---------- güvenlik başlıkları ----------

    [Fact]
    public async Task Responses_carry_security_headers_and_api_is_not_cached()
    {
        var response = await factory.CreateClient().GetAsync("/api/health");

        string H(string name) => response.Headers.TryGetValues(name, out var v) ? v.Single() : "";
        Assert.Equal("nosniff", H("X-Content-Type-Options"));
        Assert.Equal("DENY", H("X-Frame-Options"));
        Assert.Contains("frame-ancestors 'none'", H("Content-Security-Policy"));
        Assert.Contains("script-src 'self'", H("Content-Security-Policy"));
        Assert.DoesNotContain("unsafe-inline", H("Content-Security-Policy").Split(';').Single(d => d.Trim().StartsWith("script-src")));
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Error_responses_also_carry_security_headers()
    {
        var response = await factory.CreateClient().GetAsync("/api/emission-reports");   // oturumsuz → 401

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
    }

    // ---------- istek sınırlama ----------

    [Fact]
    public async Task Repeated_login_attempts_are_rate_limited()
    {
        var client = factory.WithWebHostBuilder(b => b
            .UseSetting("RateLimiting:Enabled", "true")
            .UseSetting("RateLimiting:loginPerMinute", "3")).CreateClient();

        var statuses = new List<HttpStatusCode>();
        HttpResponseMessage last = null!;
        for (var i = 0; i < 4; i++)
        {
            last = await client.PostAsJsonAsync("/api/auth/login", new { username = "sirket1", password = "wrong-password-" + i });
            statuses.Add(last.StatusCode);
        }

        Assert.All(statuses.Take(3), s => Assert.NotEqual(HttpStatusCode.TooManyRequests, s));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[3]);
        Assert.True(last.Headers.Contains("Retry-After"));
        using var body = JsonDocument.Parse(await last.Content.ReadAsStringAsync());
        Assert.Equal(Security.TooManyRequestsMessage, body.RootElement.GetProperty("message").GetString());
        Assert.Equal("rate_limited", body.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Ordinary_endpoints_are_not_rate_limited()
    {
        var client = factory.WithWebHostBuilder(b => b
            .UseSetting("RateLimiting:Enabled", "true")
            .UseSetting("RateLimiting:loginPerMinute", "1")).CreateClient();

        for (var i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health")).StatusCode);
    }

    // ---------- canlı ortam korumaları ----------

    private static WebApplication AppFor(string environment, string connectionString)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration["ConnectionStrings:Default"] = connectionString;
        return builder.Build();
    }

    [Fact]
    public void Production_refuses_the_development_database_password()
    {
        var app = AppFor(Environments.Production, $"Host=db;Database=mrvtr;Username=mrvtr;Password={ProductionGuards.DevelopmentDbPassword}");

        var ex = Assert.Throws<InvalidOperationException>(() => ProductionGuards.Check(app));
        Assert.Contains("development database password", ex.Message);
    }

    [Fact]
    public void Production_with_a_real_password_and_development_with_the_dev_password_both_start()
    {
        ProductionGuards.Check(AppFor(Environments.Production, "Host=db;Database=mrvtr;Username=mrvtr;Password=S3cure-Real"));
        ProductionGuards.Check(AppFor(Environments.Development, $"Host=127.0.0.1;Password={ProductionGuards.DevelopmentDbPassword}"));
    }

    [Fact]
    public void General_settings_file_contains_no_connection_string()
    {
        // Herkese açık repoda genel ayar dosyası parola taşımaz; yerel geliştirme parolası yalnız appsettings.Development.json'da
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        Assert.True(File.Exists(path), path);
        Assert.DoesNotContain("Password", File.ReadAllText(path), StringComparison.OrdinalIgnoreCase);
    }
}
