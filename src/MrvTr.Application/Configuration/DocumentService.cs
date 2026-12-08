using MrvTr.Application.Common;
using MrvTr.Application.Messaging;
using MrvTr.Infrastructure.Email;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Configuration;

/// <summary>
/// Belgeler (Config › Companies › Documents, Config › Verifiers › Documents): dosya sunucuda saklanır, en fazla 10 MB.
/// Sahip: "company" + şirket Ref'i (şirket hesabı) · "verifier" + doğrulayıcı kurum Id'si (doğrulayıcı hesabı).
/// </summary>
public sealed class DocumentService(UserManager<ApplicationUser> userManager, MrvTrDbContext db, MrvTr.Infrastructure.Files.IVirusScanner scanner,
    DocumentStore store)
{
    private static Result<object> Ok(object value) => Result<object>.Success(value);
    private static Result<object> Ok() => Result<object>.Success(Nothing.Value);
    private static Result<object> CreatedAt(string location, object body) => Result<object>.Success(new Common.CreatedAt(location, body));

    public const long MaxSize = 10 * 1024 * 1024;

    private async Task<(ApplicationUser? me, Organization? org, Error? error)> OwnerAsync(Actor actor, string ownerType, string owner, bool write)
    {
        var me = actor.User;
        if (me is null) return (null, null, Error.Forbidden());
        var org = await db.Organizations.FindAsync(me.OrganizationId);
        if (org is null) return (me, null, Error.Forbidden());
        if (write && me.Role == OrgRole.SaltOkuyucu) return (me, org, Error.Forbidden());
        bool ok = ownerType switch
        {
            "company" => org.Type == OrganizationType.Sirket && await db.ConfigCompanies.AnyAsync(c => c.AccountId == org.Id && c.Ref == owner),
            "verifier" => org.Type == OrganizationType.Dogrulayici && Guid.TryParse(owner, out var vid)
                && await MrvTr.Application.Configuration.ConfigService.VerifierCompanies(db, org.Id).AnyAsync(o => o.Id == vid),
            _ => false,
        };
        return ok ? (me, org, null) : (me, org, Error.NotFound());
    }
    public async Task<Result<object>> List(Actor actor, string ownerType, string owner)
    {
        var (_, org, error) = await OwnerAsync(actor, ownerType, owner, false);
        if (error is not null) return error;
        var docs = await db.StoredDocuments.AsNoTracking()
            .Where(d => d.OrgId == org!.Id && d.OwnerType == ownerType && d.OwnerKey == owner).OrderBy(d => d.UploadedAt)
            .Select(d => new { d.Id, name = d.FileName, at = d.UploadedAt, by = d.UploadedBy, d.Size }).ToListAsync();
        return Ok(new { documents = docs });
    }
    public async Task<Result<object>> Upload(Actor actor, string ownerType, string owner, IncomingFile? file)
    {
        var (me, org, error) = await OwnerAsync(actor, ownerType, owner, true);
        if (error is not null) return error;
        if (file is null || file.Length == 0) return Error.BadRequest("Please select a file.");
        if (file.Length > MaxSize) return Error.BadRequest("The document is too large (maximum 10 MB).");
        using var ms = new MemoryStream();
        await using (var input = file.OpenReadStream()) await input.CopyToAsync(ms);
        var name = Path.GetFileName(file.FileName);
        // Tür beyaz listesi + içerik doğrulama: içerik türünü sunucu belirler
        var content = ms.ToArray();
        var (contentType, typeError) = DocumentRules.Check(name, content);
        if (typeError is not null)
        {
            MrvTr.Infrastructure.Telemetry.DocumentsRejected.Add(1, new KeyValuePair<string, object?>("reason", typeError == DocumentRules.NotAllowedMessage ? "type" : "content"));
            return Error.Invalid(typeError);
        }
        var (verdict, detail) = await scanner.ScanAsync(content, CancellationToken.None);
        if (verdict == MrvTr.Infrastructure.Files.ScanVerdict.Infected)
        {
            MrvTr.Infrastructure.Telemetry.DocumentsRejected.Add(1, new KeyValuePair<string, object?>("reason", "virus"));
            return Error.Invalid("The file was rejected by the virus scanner.");
        }
        if (verdict == MrvTr.Infrastructure.Files.ScanVerdict.Unavailable) return Error.Unavailable("The virus scanner is not available. Please try again later.");
        var d = new StoredDocument
        {
            OrgId = org!.Id, OwnerType = ownerType, OwnerKey = owner, FileName = name.Length > 250 ? name[..250] : name,
            ContentType = contentType!,
            Size = file.Length, UploadedBy = me!.FullName ?? me.UserName ?? "",
        };
        // İçerik önce yerine (veritabanı ya da dış depo), sonra kayıt; kayıt yazılamazsa dış depodaki dosya geri alınır
        await store.PutAsync(d, content, CancellationToken.None);
        db.StoredDocuments.Add(d);
        try { await db.SaveChangesAsync(); }
        catch { await store.UndoPutAsync(d); throw; }
        return Ok(new { d.Id, name = d.FileName, at = d.UploadedAt, by = d.UploadedBy, d.Size });
    }
    public async Task<Result<object>> Download(Actor actor, Guid id)
    {
        var me = actor.User;
        if (me is null) return Error.Forbidden();
        var d = await db.StoredDocuments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.OrgId == me.OrganizationId);
        if (d is null) return Error.NotFound();
        // parmak izi doğrulanır: depoda değiştirilmiş / bozulmuş içerik kullanıcıya verilmez (DocumentContentException → 500)
        return Ok(new FileDownload(await store.ReadAsync(d, CancellationToken.None), d.ContentType, d.FileName));
    }
    public async Task<Result<object>> Delete(Actor actor, Guid id)
    {
        var me = actor.User;
        if (me is null) return Error.Forbidden();
        if (me.Role == OrgRole.SaltOkuyucu) return Error.Forbidden();
        var d = await db.StoredDocuments.FirstOrDefaultAsync(x => x.Id == id && x.OrgId == me.OrganizationId);
        if (d is null) return Error.NotFound();
        db.StoredDocuments.Remove(d);
        await db.SaveChangesAsync();
        await store.DeleteContentAsync([d.StorageKey]);   // kayıt silindikten sonra dış depodaki dosya
        return Ok(new { deleted = true });
    }
}
