using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Application.Configuration;
using MrvTr.Domain;
using MrvTr.Infrastructure.Files;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// Belge deposu (KK-013): içerik diskte / dış depoda, veritabanında kayıt + SHA-256. Değiştirilmiş ya da kayıp içerik
/// verilmez; silinen belgenin dosyası silinir; sahipsiz dosyalar temizlenir; eski belgeler veritabanından taşınır.
/// </summary>
public sealed class DocumentStorageTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>, IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "mrvtr-docs-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }

    private WebApplicationFactory<Program> OnDisk() => factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
    {
        foreach (var d in s.Where(d => d.ServiceType == typeof(IDocumentStorage)).ToList()) s.Remove(d);
        s.AddSingleton<IDocumentStorage>(new FileSystemDocumentStorage(root));
    }));

    private string FileOf(Guid id) { var key = id.ToString("N"); return Path.Combine(root, key[..2], key); }

    private static async Task<(HttpClient Client, string Company)> CompanyAsync(WebApplicationFactory<Program> app)
    {
        var client = app.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = "sirket", password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        var company = await client.PostAsJsonAsync("/api/config/companies", new
        {
            nature = "ISM Company", number = "1", name = "Depo " + Guid.NewGuid().ToString("N")[..6], address = "a", city = "b", country = "Türkiye", ppb = "x",
            contact = new { name = "x", phone = "2120000000", email = "x@example.com" },
        });
        company.EnsureSuccessStatusCode();
        return (client, JsonDocument.Parse(await company.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString()!);
    }

    private static async Task<Guid> UploadAsync(HttpClient client, string company, string text)
    {
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(text));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        var form = new MultipartFormDataContent { { new StringContent("company"), "ownerType" }, { new StringContent(company), "owner" }, { file, "file", "kanit.txt" } };
        var r = await client.PostAsync("/api/documents", form);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();
    }

    private async Task<StoredDocument> RowAsync(Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<MrvTrDbContext>().StoredDocuments.AsNoTracking().SingleAsync(d => d.Id == id);
    }

    [Fact]
    public async Task On_disk_the_content_is_a_file_and_the_database_keeps_its_fingerprint()
    {
        var (client, company) = await CompanyAsync(OnDisk());
        var id = await UploadAsync(client, company, "çevre belgesi 1");

        Assert.Equal("çevre belgesi 1", await File.ReadAllTextAsync(FileOf(id)));
        var row = await RowAsync(id);
        Assert.Null(row.Content);
        Assert.Equal(id.ToString("N"), row.StorageKey);
        Assert.Equal(DocumentStore.Hash(Encoding.UTF8.GetBytes("çevre belgesi 1")), row.Sha256);

        var download = await client.GetAsync($"/api/documents/{id}");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("çevre belgesi 1", await download.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Changed_or_missing_file_is_not_served()
    {
        var (client, company) = await CompanyAsync(OnDisk());
        var changed = await UploadAsync(client, company, "asıl içerik");
        var missing = await UploadAsync(client, company, "kaybolacak içerik");
        await File.WriteAllTextAsync(FileOf(changed), "değiştirilmiş içerik");
        File.Delete(FileOf(missing));

        foreach (var id in new[] { changed, missing })
        {
            var r = await client.GetAsync($"/api/documents/{id}");
            Assert.Equal(HttpStatusCode.InternalServerError, r.StatusCode);
            var body = await r.Content.ReadAsStringAsync();
            Assert.DoesNotContain("içerik", body);   // değiştirilmiş içerik kullanıcıya gitmez
            Assert.True(JsonDocument.Parse(body).RootElement.TryGetProperty("requestId", out _));
        }

        await using var scope = OnDisk().Services.CreateAsyncScope();
        var (_, problems) = await scope.ServiceProvider.GetRequiredService<DocumentStore>().VerifyAllAsync(CancellationToken.None);
        Assert.Contains(problems, p => p.StartsWith(changed.ToString()) && p.EndsWith("integrity"));
        Assert.Contains(problems, p => p.StartsWith(missing.ToString()) && p.EndsWith("missing"));
    }

    [Fact]
    public async Task Deleting_a_document_or_its_company_deletes_the_files()
    {
        var (client, company) = await CompanyAsync(OnDisk());
        var single = await UploadAsync(client, company, "tek belge");
        var withCompany = await UploadAsync(client, company, "şirketle silinecek");

        (await client.DeleteAsync($"/api/documents/{single}")).EnsureSuccessStatusCode();
        Assert.False(File.Exists(FileOf(single)));

        (await client.DeleteAsync($"/api/config/companies/{company}")).EnsureSuccessStatusCode();
        Assert.False(File.Exists(FileOf(withCompany)));
    }

    [Fact]
    public async Task Orphan_sweep_removes_only_old_files_without_a_record()
    {
        var app = OnDisk();
        var (client, company) = await CompanyAsync(app);
        var kept = await UploadAsync(client, company, "kaydı olan belge");
        var oldOrphan = Guid.NewGuid();
        var newOrphan = Guid.NewGuid();
        foreach (var id in new[] { oldOrphan, newOrphan })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileOf(id))!);
            await File.WriteAllTextAsync(FileOf(id), "sahipsiz");
        }
        File.SetLastWriteTimeUtc(FileOf(oldOrphan), DateTime.UtcNow.AddHours(-2));
        File.SetLastWriteTimeUtc(FileOf(kept), DateTime.UtcNow.AddHours(-2));

        await using var scope = app.Services.CreateAsyncScope();
        var removed = await scope.ServiceProvider.GetRequiredService<DocumentStore>().SweepOrphansAsync(CancellationToken.None);

        Assert.Equal(1, removed);
        Assert.False(File.Exists(FileOf(oldOrphan)));   // kaydı yok, eski: silindi
        Assert.True(File.Exists(FileOf(newOrphan)));    // yüklemesi sürüyor olabilir: bekler
        Assert.True(File.Exists(FileOf(kept)));         // kaydı var: dokunulmaz
    }

    [Fact]
    public async Task Documents_in_the_database_are_moved_to_the_configured_storage()
    {
        // eski sürümden kalan, içeriği veritabanında duran iki belge (biri bozuk parmak izli)
        var org = await OrgIdAsync();
        var good = new StoredDocument { OrgId = org, OwnerType = "company", OwnerKey = "eski", FileName = "eski.txt", ContentType = "text/plain",
            Content = Encoding.UTF8.GetBytes("eski belge"), Size = 10, Sha256 = DocumentStore.Hash(Encoding.UTF8.GetBytes("eski belge")) };
        var corrupt = new StoredDocument { OrgId = org, OwnerType = "company", OwnerKey = "eski", FileName = "bozuk.txt", ContentType = "text/plain",
            Content = Encoding.UTF8.GetBytes("bozulmuş"), Size = 8, Sha256 = DocumentStore.Hash(Encoding.UTF8.GetBytes("asıl")) };
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MrvTrDbContext>();
            db.StoredDocuments.AddRange(good, corrupt);
            await db.SaveChangesAsync();
        }

        await using (var scope = OnDisk().Services.CreateAsyncScope())
        {
            var (moved, skipped) = await scope.ServiceProvider.GetRequiredService<DocumentStore>().MoveToStorageAsync(CancellationToken.None);
            Assert.True(moved >= 1);
            Assert.Equal(1, skipped);
        }

        var movedRow = await RowAsync(good.Id);
        Assert.Null(movedRow.Content);
        Assert.Equal("eski belge", await File.ReadAllTextAsync(FileOf(good.Id)));
        Assert.NotNull((await RowAsync(corrupt.Id)).Content);   // bozuk belge taşınmadı, veritabanında duruyor
        Assert.False(File.Exists(FileOf(corrupt.Id)));
    }

    [Fact]
    public async Task In_the_database_the_fingerprint_is_checked_too()
    {
        var (client, company) = await CompanyAsync(factory);   // varsayılan: içerik veritabanında
        var id = await UploadAsync(client, company, "veritabanındaki belge");
        var row = await RowAsync(id);
        Assert.NotNull(row.Content);
        Assert.Null(row.StorageKey);

        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<MrvTrDbContext>().StoredDocuments.Where(d => d.Id == id)
                .ExecuteUpdateAsync(u => u.SetProperty(d => d.Content, Encoding.UTF8.GetBytes("elle değiştirildi")));

        Assert.Equal(HttpStatusCode.InternalServerError, (await client.GetAsync($"/api/documents/{id}")).StatusCode);
    }

    private async Task<Guid> OrgIdAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<MrvTrDbContext>().Organizations
            .Where(o => o.Type == OrganizationType.Sirket).Select(o => o.Id).FirstAsync();
    }
}
