using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Configuration;

namespace MrvTr.Infrastructure.Files;

/// <summary>
/// Yüklenen belgelerin içeriğinin durduğu yer (KK-013). <c>Storage:Documents:Provider</c> ile seçilir:
/// <list type="bullet">
/// <item><c>Database</c> (varsayılan): içerik veritabanında (<c>StoredDocuments.Content</c>). Tek yedek her şeyi kapsar; belge
/// hacmi büyüdükçe veritabanı ve yedekleri büyür.</item>
/// <item><c>FileSystem</c>: sunucu diskinde (<c>Storage:Documents:Path</c>). Kalıcı bir disk / bağlı birim olmalı.</item>
/// <item><c>S3</c>: S3 uyumlu nesne deposu (AWS S3, MinIO, Cloudflare R2 …).</item>
/// </list>
/// Veritabanında her durumda belgenin kaydı ve SHA-256 parmak izi durur; dış depoda yalnız içerik.
/// </summary>
public interface IDocumentStorage
{
    /// <summary>Sağlayıcı adı (Database / FileSystem / S3).</summary>
    string Provider { get; }

    /// <summary>İçerik dış depoda mı? (Database'te false: içerik kayıtla birlikte veritabanına yazılır.)</summary>
    bool IsExternal { get; }

    Task WriteAsync(string key, byte[] content, string contentType, CancellationToken token);

    /// <summary>İçerik; anahtar depoda yoksa null.</summary>
    Task<byte[]?> ReadAsync(string key, CancellationToken token);

    /// <summary>Anahtar yoksa hata vermez.</summary>
    Task DeleteAsync(string key, CancellationToken token);

    /// <summary>Depodaki bütün anahtarlar ve yazılma zamanları (sahipsiz dosya temizliği için).</summary>
    IAsyncEnumerable<(string Key, DateTime WrittenAt)> ListAsync(CancellationToken token);

    /// <summary>Depoya ulaşılıyor ve yazılabiliyor mu (sağlık kontrolü).</summary>
    Task<bool> IsAvailableAsync(CancellationToken token);
}

/// <summary>Anahtar biçimi: belgenin kimliği, 32 küçük onaltılık karakter. Dosya yolu ve nesne adı olarak güvenlidir.</summary>
public static partial class DocumentKeys
{
    [GeneratedRegex("^[0-9a-f]{32}$")]
    private static partial Regex Pattern();

    public static string For(Guid documentId) => documentId.ToString("N");

    public static string Checked(string key) =>
        Pattern().IsMatch(key) ? key : throw new ArgumentException("Invalid document storage key.", nameof(key));
}

public static class DocumentStorageFactory
{
    public static IDocumentStorage Create(IConfiguration config)
    {
        var provider = config["Storage:Documents:Provider"] ?? "Database";
        return provider.ToLowerInvariant() switch
        {
            "database" => new DatabaseDocumentStorage(),
            "filesystem" => new FileSystemDocumentStorage(config["Storage:Documents:Path"]
                ?? throw new InvalidOperationException("Storage:Documents:Path is required for the FileSystem document storage.")),
            "s3" => S3DocumentStorage.FromConfig(config),
            _ => throw new InvalidOperationException($"Unknown Storage:Documents:Provider '{provider}' (Database, FileSystem or S3)."),
        };
    }
}

/// <summary>İçerik veritabanında; dış depo işlemleri kullanılmaz.</summary>
public sealed class DatabaseDocumentStorage : IDocumentStorage
{
    public string Provider => "Database";
    public bool IsExternal => false;
    public Task WriteAsync(string key, byte[] content, string contentType, CancellationToken token) => throw new NotSupportedException();
    public Task<byte[]?> ReadAsync(string key, CancellationToken token) => Task.FromResult<byte[]?>(null);
    public Task DeleteAsync(string key, CancellationToken token) => Task.CompletedTask;
    public async IAsyncEnumerable<(string Key, DateTime WrittenAt)> ListAsync([EnumeratorCancellation] CancellationToken token)
    {
        await Task.CompletedTask;
        yield break;
    }
    public Task<bool> IsAvailableAsync(CancellationToken token) => Task.FromResult(true);
}

/// <summary>
/// Sunucu diski: <c>{Path}/ab/abcdef…</c> (ilk iki karakterle alt klasör; tek klasörde yüz binlerce dosya birikmez).
/// Yazma önce geçici dosyaya yapılır, sonra yeniden adlandırılır: yarım yazılmış dosya hiçbir zaman belge olarak görünmez.
/// </summary>
public sealed class FileSystemDocumentStorage(string root) : IDocumentStorage
{
    private const string TempSuffix = ".tmp";
    private readonly string root = Path.GetFullPath(root);

    public string Provider => "FileSystem";
    public bool IsExternal => true;

    private string PathOf(string key)
    {
        key = DocumentKeys.Checked(key);
        return Path.Combine(root, key[..2], key);
    }

    public async Task WriteAsync(string key, byte[] content, string contentType, CancellationToken token)
    {
        var path = PathOf(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + TempSuffix;
        try
        {
            await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.WriteThrough))
                await file.WriteAsync(content, token);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    public async Task<byte[]?> ReadAsync(string key, CancellationToken token)
    {
        var path = PathOf(key);
        return File.Exists(path) ? await File.ReadAllBytesAsync(path, token) : null;
    }

    public Task DeleteAsync(string key, CancellationToken token)
    {
        var path = PathOf(key);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    public async IAsyncEnumerable<(string Key, DateTime WrittenAt)> ListAsync([EnumeratorCancellation] CancellationToken token)
    {
        if (!Directory.Exists(root)) yield break;
        foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            token.ThrowIfCancellationRequested();
            var name = Path.GetFileName(path);
            if (name.EndsWith(TempSuffix, StringComparison.Ordinal)) continue;
            yield return (name, File.GetLastWriteTimeUtc(path));
        }
        await Task.CompletedTask;
    }

    public async Task<bool> IsAvailableAsync(CancellationToken token)
    {
        try
        {
            Directory.CreateDirectory(root);
            var probe = Path.Combine(root, ".health" + TempSuffix);
            await File.WriteAllBytesAsync(probe, [1], token);
            File.Delete(probe);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}

/// <summary>S3 uyumlu nesne deposu. Kova (bucket) önceden oluşturulmuş olmalı; uygulama kova oluşturmaz.</summary>
public sealed class S3DocumentStorage(IAmazonS3 client, string bucket, string prefix) : IDocumentStorage
{
    public string Provider => "S3";
    public bool IsExternal => true;

    public static S3DocumentStorage FromConfig(IConfiguration config)
    {
        string Required(string key) => config[$"Storage:Documents:S3:{key}"] is { Length: > 0 } v
            ? v : throw new InvalidOperationException($"Storage:Documents:S3:{key} is required for the S3 document storage.");
        var s3 = new AmazonS3Config
        {
            ServiceURL = config["Storage:Documents:S3:ServiceUrl"] is { Length: > 0 } url ? url : null,
            AuthenticationRegion = config["Storage:Documents:S3:Region"] ?? "us-east-1",
            // MinIO ve benzerleri kova adını alan adında değil yolda bekler
            ForcePathStyle = config.GetValue("Storage:Documents:S3:ForcePathStyle", true),
            // Ek sağlama toplamları yalnız gerektiğinde: birçok S3 uyumlu depo (MinIO, R2 …) yeni varsayılanı desteklemez
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        };
        if (s3.ServiceURL is null) s3.RegionEndpoint = Amazon.RegionEndpoint.GetBySystemName(s3.AuthenticationRegion);
        var client = new AmazonS3Client(new BasicAWSCredentials(Required("AccessKey"), Required("SecretKey")), s3);
        return new S3DocumentStorage(client, Required("Bucket"), config["Storage:Documents:S3:Prefix"] ?? "documents/");
    }

    private string ObjectKey(string key) => prefix + DocumentKeys.Checked(key);

    public async Task WriteAsync(string key, byte[] content, string contentType, CancellationToken token)
    {
        using var body = new MemoryStream(content, writable: false);
        await client.PutObjectAsync(new PutObjectRequest
        {
            BucketName = bucket, Key = ObjectKey(key), InputStream = body, ContentType = contentType, AutoCloseStream = false,
        }, token);
    }

    public async Task<byte[]?> ReadAsync(string key, CancellationToken token)
    {
        try
        {
            using var response = await client.GetObjectAsync(bucket, ObjectKey(key), token);
            using var ms = new MemoryStream();
            await response.ResponseStream.CopyToAsync(ms, token);
            return ms.ToArray();
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public Task DeleteAsync(string key, CancellationToken token) => client.DeleteObjectAsync(bucket, ObjectKey(key), token);

    public async IAsyncEnumerable<(string Key, DateTime WrittenAt)> ListAsync([EnumeratorCancellation] CancellationToken token)
    {
        var request = new ListObjectsV2Request { BucketName = bucket, Prefix = prefix };
        ListObjectsV2Response response;
        do
        {
            response = await client.ListObjectsV2Async(request, token);
            foreach (var o in response.S3Objects ?? [])
                yield return (o.Key[prefix.Length..], o.LastModified?.ToUniversalTime() ?? DateTime.UtcNow);
            request.ContinuationToken = response.NextContinuationToken;
        } while (response.IsTruncated == true);
    }

    public async Task<bool> IsAvailableAsync(CancellationToken token)
    {
        try
        {
            await client.ListObjectsV2Async(new ListObjectsV2Request { BucketName = bucket, Prefix = prefix, MaxKeys = 1 }, token);
            return true;
        }
        catch (Exception ex) when (ex is AmazonServiceException or HttpRequestException or AmazonClientException)
        {
            return false;
        }
    }
}
