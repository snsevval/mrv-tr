using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.Configuration;
using MrvTr.Infrastructure.Files;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// S3 uyumlu depo (KK-013), gerçek bir S3 API sunucusuna karşı (adobe/s3mock konteyneri): yazma, okuma, listeleme, silme,
/// erişilebilirlik; ve uygulamanın yalnız ayarla (Storage:Documents:Provider = S3) bu depoyu kullanması.
/// </summary>
public sealed class S3DocumentStorageTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>, IAsyncLifetime
{
    private const string Bucket = "mrvtr-docs";

    // sürüm etiketi olmayan imaj, özetle sabit: testin sonucu "latest" değişince değişmesin
    private readonly IContainer s3 = new ContainerBuilder("adobe/s3mock@sha256:ab01a6946750f451ca215a47e91030695b260e4003b8a5a6201d25029b8fca92")
        .WithEnvironment("COM_ADOBE_TESTING_S3MOCK_STORE_INITIAL_BUCKETS", Bucket)
        .WithPortBinding(9090, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(9090).ForPath("/")))
        .Build();

    public Task InitializeAsync() => s3.StartAsync();
    public Task DisposeAsync() => s3.DisposeAsync().AsTask();

    private Dictionary<string, string?> Settings(string bucket = Bucket) => new()
    {
        ["Storage:Documents:Provider"] = "S3",
        ["Storage:Documents:S3:ServiceUrl"] = $"http://{s3.Hostname}:{s3.GetMappedPublicPort(9090)}",
        ["Storage:Documents:S3:Bucket"] = bucket,
        ["Storage:Documents:S3:AccessKey"] = "test",
        ["Storage:Documents:S3:SecretKey"] = "test",
    };

    private IDocumentStorage Storage(string bucket = Bucket) =>
        DocumentStorageFactory.Create(new ConfigurationBuilder().AddInMemoryCollection(Settings(bucket)).Build());

    [Fact]
    public async Task Write_read_list_and_delete()
    {
        var storage = Storage();
        var key = DocumentKeys.For(Guid.NewGuid());
        var content = Encoding.UTF8.GetBytes("S3'teki belge");

        Assert.True(await storage.IsAvailableAsync(CancellationToken.None));
        await storage.WriteAsync(key, content, "text/plain", CancellationToken.None);
        Assert.Equal(content, await storage.ReadAsync(key, CancellationToken.None));

        var listed = new List<string>();
        await foreach (var (k, _) in storage.ListAsync(CancellationToken.None)) listed.Add(k);
        Assert.Contains(key, listed);

        await storage.DeleteAsync(key, CancellationToken.None);
        Assert.Null(await storage.ReadAsync(key, CancellationToken.None));
        await storage.DeleteAsync(key, CancellationToken.None);   // olmayanı silmek hata değil
    }

    [Fact]
    public async Task Missing_bucket_is_reported_as_unavailable()
    {
        Assert.False(await Storage("olmayan-kova").IsAvailableAsync(CancellationToken.None));
    }

    [Fact]
    public void Keys_that_are_not_document_ids_are_refused()
    {
        Assert.Throws<ArgumentException>(() => DocumentKeys.Checked("../../etc/passwd"));
        Assert.Throws<ArgumentException>(() => DocumentKeys.Checked("ABC"));
    }

    [Fact]
    public async Task Application_uses_S3_when_configured()
    {
        var app = factory.WithWebHostBuilder(b => { foreach (var (k, v) in Settings()) b.UseSetting(k, v); });
        var client = app.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = "sirket", password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        var company = await client.PostAsJsonAsync("/api/config/companies", new
        {
            nature = "ISM Company", number = "1", name = "S3 " + Guid.NewGuid().ToString("N")[..6], address = "a", city = "b", country = "Türkiye", ppb = "x",
            contact = new { name = "x", phone = "2120000000", email = "x@example.com" },
        });
        var owner = JsonDocument.Parse(await company.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString()!;
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes("S3 üzerinden"));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        var upload = await client.PostAsync("/api/documents", new MultipartFormDataContent
            { { new StringContent("company"), "ownerType" }, { new StringContent(owner), "owner" }, { file, "file", "s3.txt" } });
        Assert.True(upload.IsSuccessStatusCode, await upload.Content.ReadAsStringAsync());
        var id = JsonDocument.Parse(await upload.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        Assert.Equal(Encoding.UTF8.GetBytes("S3 üzerinden"), await Storage().ReadAsync(DocumentKeys.For(id), CancellationToken.None));
        Assert.Equal("S3 üzerinden", await client.GetStringAsync($"/api/documents/{id}"));
        var health = JsonDocument.Parse(await client.GetStringAsync("/api/health/ready")).RootElement;
        Assert.Equal("Healthy", health.GetProperty("checks").GetProperty("document-storage").GetString());
    }
}
