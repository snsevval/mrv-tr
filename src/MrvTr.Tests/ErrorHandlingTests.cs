using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Api.Hosting;

namespace MrvTr.Tests;

/// <summary>Testte beklenmeyen hata üretmek için uç nokta (yalnız bu testlerde uygulamaya eklenir).</summary>
[ApiController]
[Route("api/__test")]
public class ThrowingTestController : ControllerBase
{
    public const string Secret = "connection string Password=very-secret";

    [HttpGet("boom")]
    public IActionResult Boom() => throw new InvalidOperationException(Secret);
}

/// <summary>
/// Sağlamlaştırma 2: beklenmeyen hata iç ayrıntı sızdırmadan tek biçimde döner, her yanıt takip numarası taşır.
/// </summary>
public class ErrorHandlingTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private HttpClient ClientWithThrowingEndpoint() => factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        s.AddControllers().AddApplicationPart(typeof(ThrowingTestController).Assembly))).CreateClient();

    [Fact]
    public async Task Unhandled_exception_returns_generic_message_with_request_id_and_no_internal_details()
    {
        var client = ClientWithThrowingEndpoint();

        var response = await client.GetAsync("/api/__test/boom");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("very-secret", raw);
        Assert.DoesNotContain("InvalidOperationException", raw);

        using var body = JsonDocument.Parse(raw);
        Assert.Equal(ErrorHandling.UnexpectedErrorMessage, body.RootElement.GetProperty("message").GetString());
        var requestId = body.RootElement.GetProperty("requestId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(requestId));
        Assert.Equal(requestId, response.Headers.GetValues(ErrorHandling.RequestIdHeader).Single());
    }

    [Fact]
    public async Task Every_response_carries_a_request_id()
    {
        var response = await factory.CreateClient().GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Matches("^[a-f0-9]{12}$", response.Headers.GetValues(ErrorHandling.RequestIdHeader).Single());
    }

    [Fact]
    public async Task Valid_incoming_request_id_is_kept_invalid_one_is_replaced()
    {
        var client = factory.CreateClient();

        using var valid = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        valid.Headers.Add(ErrorHandling.RequestIdHeader, "proxy-abc.123");
        Assert.Equal("proxy-abc.123", (await client.SendAsync(valid)).Headers.GetValues(ErrorHandling.RequestIdHeader).Single());

        using var invalid = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        invalid.Headers.Add(ErrorHandling.RequestIdHeader, "<script>alert(1)</script>");
        Assert.Matches("^[a-f0-9]{12}$", (await client.SendAsync(invalid)).Headers.GetValues(ErrorHandling.RequestIdHeader).Single());
    }

    [Fact]
    public async Task Controller_errors_keep_their_own_message()
    {
        // Oturumsuz korumalı uç nokta: 401, gövde ya boş ya kendi mesajı — genel "beklenmeyen hata" değil
        var response = await factory.CreateClient().GetAsync("/api/emission-reports");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain(ErrorHandling.UnexpectedErrorMessage, await response.Content.ReadAsStringAsync());
    }
}
