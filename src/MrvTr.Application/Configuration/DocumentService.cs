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
public sealed class DocumentService(UserManager<ApplicationUser> userManager, MrvTrDbContext db)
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
        var d = new StoredDocument
        {
            OrgId = org!.Id, OwnerType = ownerType, OwnerKey = owner, FileName = name.Length > 250 ? name[..250] : name,
            ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            Size = file.Length, Content = ms.ToArray(), UploadedBy = me!.FullName ?? me.UserName ?? "",
        };
        db.StoredDocuments.Add(d);
        await db.SaveChangesAsync();
        return Ok(new { d.Id, name = d.FileName, at = d.UploadedAt, by = d.UploadedBy, d.Size });
    }
    public async Task<Result<object>> Download(Actor actor, Guid id)
    {
        var me = actor.User;
        if (me is null) return Error.Forbidden();
        var d = await db.StoredDocuments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.OrgId == me.OrganizationId);
        return d is null ? Error.NotFound() : Ok(new FileDownload(d.Content, d.ContentType, d.FileName));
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
        return Ok(new { deleted = true });
    }
}
