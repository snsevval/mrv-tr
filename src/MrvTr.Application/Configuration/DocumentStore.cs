using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MrvTr.Domain;
using MrvTr.Infrastructure;
using MrvTr.Infrastructure.Files;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Configuration;

/// <summary>Belge içeriği bulunamadı ya da parmak izi tutmuyor (değiştirilmiş / bozulmuş). Kullanıcıya genel 500 döner, ayrıntı loga.</summary>
public sealed class DocumentContentException(Guid documentId, string problem)
    : Exception($"Document {documentId}: content {problem}.")
{
    public Guid DocumentId { get; } = documentId;
    public string Problem { get; } = problem;
}

/// <summary>
/// Belge içeriğinin yaşam döngüsü (KK-013): nereye yazılacağı (veritabanı ya da dış depo), okunurken SHA-256 doğrulaması,
/// silinen kaydın içeriğinin depodan silinmesi; işletme komutları (taşıma, doğrulama) ve sahipsiz dosya temizliği.
/// </summary>
public sealed class DocumentStore(MrvTrDbContext db, IDocumentStorage storage, ILogger<DocumentStore> log)
{
    /// <summary>Yazılmış ama kaydı olmayan dosya en az bu kadar eskiyse sahipsiz sayılır (yüklemesi sürmekte olanı silmemek için).</summary>
    public static readonly TimeSpan OrphanAge = TimeSpan.FromHours(1);

    public static string Hash(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));

    public string Provider => storage.Provider;

    /// <summary>Yeni belgenin içeriğini yerine koyar. Dış depoda kayıt kaydedilmeden ÖNCE dosya yazılır.</summary>
    public async Task PutAsync(StoredDocument d, byte[] content, CancellationToken token)
    {
        d.Sha256 = Hash(content);
        if (!storage.IsExternal) { d.Content = content; return; }
        var key = DocumentKeys.For(d.Id);
        await storage.WriteAsync(key, content, d.ContentType, token);
        d.StorageKey = key;
        d.Content = null;
    }

    /// <summary>Kayıt veritabanına yazılamadıysa depoya yazılan dosyayı geri alır (alamazsa temizlik işi siler).</summary>
    public Task UndoPutAsync(StoredDocument d) => DeleteContentAsync([d.StorageKey]);

    public async Task<byte[]> ReadAsync(StoredDocument d, CancellationToken token)
    {
        var content = d.Content ?? (d.StorageKey is { } key ? await storage.ReadAsync(key, token) : null);
        if (content is null) throw Fail(d.Id, "missing");
        if (d.Sha256 is { } expected && Hash(content) != expected) throw Fail(d.Id, "integrity");
        return content;
    }

    private DocumentContentException Fail(Guid id, string problem)
    {
        Telemetry.DocumentContentFailures.Add(1, new KeyValuePair<string, object?>("problem", problem));
        log.LogError("Document {DocumentId} content {Problem} (storage {Provider})", id, problem, storage.Provider);
        return new DocumentContentException(id, problem);
    }

    /// <summary>Kayıtlar silindikten (SaveChanges) SONRA dış depodaki içeriklerini siler; silinemeyeni temizlik işi siler.</summary>
    public async Task DeleteContentAsync(IEnumerable<string?> keys)
    {
        foreach (var key in keys.OfType<string>())
            try { await storage.DeleteAsync(key, CancellationToken.None); }
            catch (Exception ex) { log.LogWarning(ex, "Could not delete document content {Key}; the orphan sweep will remove it", key); }
    }

    /// <summary>
    /// Veritabanında duran içerikleri yapılandırılmış dış depoya taşır (<c>--move-documents</c>). Belge belge ilerler, yarıda
    /// kesilirse kaldığı yerden devam eder; parmak izi tutmayan belgeyi taşımaz, raporlar.
    /// </summary>
    public async Task<(int Moved, int Skipped)> MoveToStorageAsync(CancellationToken token)
    {
        if (!storage.IsExternal) throw new InvalidOperationException("Storage:Documents:Provider is Database; there is no external storage to move documents to.");
        int moved = 0, skipped = 0;
        var failed = new HashSet<Guid>();
        while (true)
        {
            var id = await db.StoredDocuments.Where(d => d.Content != null && !failed.Contains(d.Id)).OrderBy(d => d.Id)
                .Select(d => (Guid?)d.Id).FirstOrDefaultAsync(token);
            if (id is null) break;
            var d = await db.StoredDocuments.SingleAsync(x => x.Id == id, token);
            var content = d.Content!;
            if (d.Sha256 is { } expected && Hash(content) != expected)
            {
                log.LogError("Document {DocumentId}: stored fingerprint does not match its content; not moved", d.Id);
                failed.Add(d.Id); skipped++;
                continue;
            }
            await PutAsync(d, content, token);
            await db.SaveChangesAsync(token);
            db.ChangeTracker.Clear();   // içerikler bellekte birikmesin
            moved++;
        }
        return (moved, skipped);
    }

    /// <summary>Her belgenin içeriğini okur ve parmak izini doğrular (<c>--verify-documents</c>; geri yükleme provasında da).</summary>
    public async Task<(int Checked, List<string> Problems)> VerifyAllAsync(CancellationToken token)
    {
        var ids = await db.StoredDocuments.OrderBy(d => d.Id).Select(d => d.Id).ToListAsync(token);
        var problems = new List<string>();
        foreach (var id in ids)
        {
            var d = await db.StoredDocuments.AsNoTracking().SingleAsync(x => x.Id == id, token);
            try { await ReadAsync(d, token); }
            catch (DocumentContentException ex) { problems.Add($"{d.Id} ({d.FileName}): {ex.Problem}"); }
        }
        return (ids.Count, problems);
    }

    /// <summary>
    /// Dış depoda olup veritabanında kaydı olmayan (sahipsiz) dosyaları siler: silinen belgenin dosyası depoda kalmasın
    /// (KVKK). Yalnız <see cref="OrphanAge"/>'dan eski dosyalar: yüklemesi sürmekte olan dosya silinmez.
    /// </summary>
    public async Task<int> SweepOrphansAsync(CancellationToken token)
    {
        if (!storage.IsExternal) return 0;
        var known = (await db.StoredDocuments.Where(d => d.StorageKey != null).Select(d => d.StorageKey!).ToListAsync(token)).ToHashSet();
        var before = DateTime.UtcNow - OrphanAge;
        var orphans = new List<string>();
        await foreach (var (key, writtenAt) in storage.ListAsync(token))
            if (!known.Contains(key) && writtenAt < before) orphans.Add(key);
        foreach (var key in orphans) await storage.DeleteAsync(key, token);
        if (orphans.Count > 0) log.LogInformation("Removed {Count} orphaned document files from {Provider} storage", orphans.Count, storage.Provider);
        return orphans.Count;
    }
}
