using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Application.Configuration;
using MrvTr.Infrastructure.Files;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>Belge yükleme güvenliği: tür beyaz listesi, içerikten tür doğrulama, sunucunun belirlediği içerik türü, virüs taraması.</summary>
public class DocumentSecurityTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private sealed class FakeScanner(ScanVerdict verdict) : IVirusScanner
    {
        public bool Enabled => true;
        public Task<(ScanVerdict Verdict, string? Detail)> ScanAsync(byte[] content, CancellationToken token) => Task.FromResult((verdict, (string?)"test"));
    }

    private async Task<(HttpClient client, string owner)> CompanyAsync(ScanVerdict? scanner = null)
    {
        var app = scanner is { } v
            ? factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            {
                foreach (var d in s.Where(d => d.ServiceType == typeof(IVirusScanner)).ToList()) s.Remove(d);
                s.AddSingleton<IVirusScanner>(new FakeScanner(v));
            }))
            : factory;
        var client = app.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = "sirket", password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        var company = await client.PostAsJsonAsync("/api/config/companies", new
        {
            nature = "ISM Company", number = "1", name = "Belge " + Guid.NewGuid().ToString("N")[..6], address = "a", city = "b", country = "Türkiye", ppb = "x",
            contact = new { name = "x", phone = "2120000000", email = "x@example.com" },
        });
        return (client, JsonDocument.Parse(await company.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString()!);
    }

    private static Task<HttpResponseMessage> UploadAsync(HttpClient client, string owner, string fileName, byte[] content, string claimedType = "application/octet-stream")
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(claimedType);
        var form = new MultipartFormDataContent { { new StringContent("company"), "ownerType" }, { new StringContent(owner), "owner" }, { file, "file", fileName } };
        return client.PostAsync("/api/documents", form);
    }

    private static async Task<string> MessageAsync(HttpResponseMessage r) =>
        JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("message").GetString()!;

    [Theory]
    [InlineData("rapor.pdf", "<html><script>alert(1)</script></html>")]   // adı PDF, içi HTML
    [InlineData("liste.csv", "<!DOCTYPE html><html><body>x</body></html>")]   // adı CSV, içi HTML
    [InlineData("veri.xml", "<?xml version=\"1.0\"?><svg xmlns=\"http://www.w3.org/2000/svg\"><script>x</script></svg>")]
    public async Task Disguised_content_is_rejected(string fileName, string content)
    {
        var (client, owner) = await CompanyAsync();
        var r = await UploadAsync(client, owner, fileName, System.Text.Encoding.UTF8.GetBytes(content), "application/pdf");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        Assert.Equal(DocumentRules.MismatchMessage, await MessageAsync(r));
    }

    [Theory]
    [InlineData("kurulum.exe")]
    [InlineData("sayfa.html")]
    [InlineData("logo.svg")]
    [InlineData("betik.js")]
    public async Task Disallowed_types_are_rejected(string fileName)
    {
        var (client, owner) = await CompanyAsync();
        var r = await UploadAsync(client, owner, fileName, "MZ\u0090\u0000"u8.ToArray());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        Assert.Equal(DocumentRules.NotAllowedMessage, await MessageAsync(r));
    }

    [Fact]
    public async Task Real_pdf_is_accepted_and_served_with_the_server_decided_type_as_attachment()
    {
        var (client, owner) = await CompanyAsync();
        var pdf = "%PDF-1.7\n1 0 obj<<>>endobj\ntrailer<<>>\n%%EOF"u8.ToArray();
        var up = await UploadAsync(client, owner, "doc.pdf", pdf, "text/html");   // tarayıcının söylediği tür yok sayılır
        Assert.Equal(HttpStatusCode.OK, up.StatusCode);
        var id = JsonDocument.Parse(await up.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString();

        var down = await client.GetAsync($"/api/documents/{id}");

        Assert.Equal("application/pdf", down.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", down.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("nosniff", down.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task Infected_file_is_rejected()
    {
        var (client, owner) = await CompanyAsync(ScanVerdict.Infected);
        var r = await UploadAsync(client, owner, "not.txt", "zararlı olduğu varsayılan içerik"u8.ToArray());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        Assert.Contains("virus scanner", await MessageAsync(r));
    }

    [Fact]
    public async Task File_is_not_accepted_when_the_configured_scanner_is_unreachable()
    {
        var (client, owner) = await CompanyAsync(ScanVerdict.Unavailable);
        var r = await UploadAsync(client, owner, "not.txt", "içerik"u8.ToArray());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);   // güvenli taraf: taranamayan dosya kabul edilmez
    }
}
