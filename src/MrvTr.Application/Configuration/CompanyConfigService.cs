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
/// THETIS Config › Companies — şirket hesabının MRV şirketleri sunucuda (önceden tarayıcıda tutuluyordu).
/// Okuma: hesabın tüm kullanıcıları. Yazma: kayıtlı (self register) kullanıcı; "created user" ve salt okuyucu yazamaz.
/// </summary>
public sealed class CompanyConfigService(UserManager<ApplicationUser> userManager, MrvTrDbContext db, DocumentStore documentStore)
{
    private static Result<object> Ok(object value) => Result<object>.Success(value);
    private static Result<object> Ok() => Result<object>.Success(Nothing.Value);
    private static Result<object> CreatedAt(string location, object body) => Result<object>.Success(new Common.CreatedAt(location, body));

    public record ContactDto(string? Name, string? Title, string? JobTitle, string? Address, string? Phone, string? Email);
    public record CompanyRequest(string? Ref, string? Nature, string? Number, string? Name, string? Address, string? City, string? Country,
        string? Ppb, string? Registration, string? Logo, ContactDto? Contact);

    private async Task<(ApplicationUser? me, Organization? org, bool canWrite, Error? error)> AccountAsync(Actor actor)
    {
        var me = actor.User;
        if (me is null) return (null, null, false, Error.Forbidden());
        var org = await db.Organizations.FindAsync(me.OrganizationId);
        if (org is null || org.Type != OrganizationType.Sirket) return (me, org, false, Error.Forbidden());
        bool created = await db.UserClaims.AnyAsync(c => c.UserId == me.Id && c.ClaimType == MrvTr.Application.Configuration.ConfigService.ClaimPrefix + "createdBy");
        return (me, org, me.Role != OrgRole.SaltOkuyucu && !created, null);
    }

    private static object Dto(ConfigCompany c) => new
    {
        id = c.Ref, key = c.Id, c.Nature, c.Number, c.Name, c.Address, c.City, c.Country, ppb = c.PrincipalPlaceOfBusiness, c.Registration, c.Logo,
        contact = string.IsNullOrEmpty(c.ContactJson) ? (JsonElement?)null : JsonSerializer.Deserialize<JsonElement>(c.ContactJson),
        c.CreatedBy, c.CreatedAt, c.UpdatedAt,
    };

    private static string? T(string? v, int max) { var t = (v ?? "").Trim(); return t == "" ? null : t.Length > max ? t[..max] : t; }

    private static Error? Validate(CompanyRequest r)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(r.Nature)) missing.Add("Nature");
        if (string.IsNullOrWhiteSpace(r.Name)) missing.Add("Name");
        if (string.IsNullOrWhiteSpace(r.Address)) missing.Add("Address");
        if (string.IsNullOrWhiteSpace(r.City)) missing.Add("City");
        if (string.IsNullOrWhiteSpace(r.Country)) missing.Add("Country");
        if (missing.Count > 0) return Error.BadRequest("Please fill in the mandatory fields: " + string.Join(", ", missing));
        if ((r.Logo ?? "").Length > 400_000) return Error.BadRequest("The logo is too large (maximum 300 KB).");
        return null;
    }

    private static void Apply(ConfigCompany c, CompanyRequest r)
    {
        c.Nature = T(r.Nature, 50) ?? ""; c.Number = T(r.Number, 20); c.Name = T(r.Name, 200) ?? ""; c.Address = T(r.Address, 500);
        c.City = T(r.City, 200); c.Country = T(r.Country, 100); c.PrincipalPlaceOfBusiness = T(r.Ppb, 200); c.Registration = T(r.Registration, 100);
        c.Logo = string.IsNullOrWhiteSpace(r.Logo) ? null : r.Logo;
        c.ContactJson = r.Contact is null ? null : JsonSerializer.Serialize(new
        {
            name = T(r.Contact.Name, 200), title = T(r.Contact.Title, 50), jobTitle = T(r.Contact.JobTitle, 200), address = T(r.Contact.Address, 500),
            phone = T(r.Contact.Phone, 50), email = T(r.Contact.Email, 200),
        });
        c.UpdatedAt = DateTime.UtcNow;
    }

    private async Task<string> NextRefAsync(Guid accountId)
    {
        var refs = await db.ConfigCompanies.Where(c => c.AccountId == accountId).Select(c => c.Ref).ToListAsync();
        var max = refs.Select(r => int.TryParse(r, out var n) && n < 1_000_000 ? n : 0).DefaultIfEmpty(100).Max();
        return (Math.Max(100, max) + 1).ToString();
    }
    public async Task<Result<object>> List(Actor actor)
    {
        var (_, org, canWrite, error) = await AccountAsync(actor);
        if (error is not null) return error;
        var list = await db.ConfigCompanies.AsNoTracking().Where(c => c.AccountId == org!.Id).OrderBy(c => c.Name).ToListAsync();
        return Ok(new { canWrite, companies = list.Select(Dto) });
    }
    public async Task<Result<object>> Create(Actor actor, CompanyRequest req)
    {
        var (me, org, canWrite, error) = await AccountAsync(actor);
        if (error is not null) return error;
        if (!canWrite) return Error.Forbidden("Only self-registered users can manage companies.");
        if (Validate(req) is { } bad) return bad;
        var c = new ConfigCompany { AccountId = org!.Id, Ref = await NextRefAsync(org.Id), CreatedBy = me!.FullName ?? me.UserName };
        Apply(c, req);
        db.ConfigCompanies.Add(c);
        await db.SaveChangesAsync();
        return Ok(Dto(c));
    }
    public async Task<Result<object>> Update(Actor actor, string companyRef, CompanyRequest req)
    {
        var (_, org, canWrite, error) = await AccountAsync(actor);
        if (error is not null) return error;
        if (!canWrite) return Error.Forbidden("Only self-registered users can manage companies.");
        // Önce "bu şirket kaydı senin mi?", sonra "girdi doğru mu?"
        var c = await db.ConfigCompanies.FirstOrDefaultAsync(x => x.AccountId == org!.Id && x.Ref == companyRef);
        if (c is null) return Error.NotFound();
        if (Validate(req) is { } bad) return bad;
        Apply(c, req);
        await db.SaveChangesAsync();
        return Ok(Dto(c));
    }
    public async Task<Result<object>> Delete(Actor actor, string companyRef)
    {
        var (_, org, canWrite, error) = await AccountAsync(actor);
        if (error is not null) return error;
        if (!canWrite) return Error.Forbidden("Only self-registered users can manage companies.");
        var c = await db.ConfigCompanies.FirstOrDefaultAsync(x => x.AccountId == org!.Id && x.Ref == companyRef);
        if (c is null) return Error.NotFound();
        // kurulmuş / bekleyen ortaklığı olan şirket silinemez
        if (await db.VerifierPartnerships.AnyAsync(p => p.CompanyId == org!.Id && p.CompanyRef == companyRef
                && (p.Status == PartnershipStatus.Pending || p.Status == PartnershipStatus.Established)))
            return Error.Conflict("The company has active verifier partnerships and cannot be deleted.");
        // şirketin belgeleri de silinir (tam kayıt: denetim izi silinen belgenin bilgilerini doğru yazsın)
        var documents = await db.StoredDocuments.Where(d => d.OrgId == org!.Id && d.OwnerType == "company" && d.OwnerKey == companyRef).ToListAsync();
        db.StoredDocuments.RemoveRange(documents);
        db.ConfigCompanies.Remove(c);
        await db.SaveChangesAsync();
        await documentStore.DeleteContentAsync(documents.Select(d => d.StorageKey));
        return Ok(new { deleted = true });
    }

    /// <summary>Tarayıcıda (eski sürüm) tutulan şirketlerin sunucuya aktarımı: Company ID (Ref) korunur, var olanlar atlanır.</summary>
    public async Task<Result<object>> Import(Actor actor, List<CompanyRequest> list)
    {
        var (me, org, canWrite, error) = await AccountAsync(actor);
        if (error is not null) return error;
        if (!canWrite) return Error.Forbidden("Only self-registered users can manage companies.");
        var existing = await db.ConfigCompanies.Where(c => c.AccountId == org!.Id).Select(c => new { c.Ref, c.Name }).ToListAsync();
        int added = 0;
        foreach (var r in (list ?? []).Take(200))
        {
            if (Validate(r) is not null || existing.Any(e => e.Ref == r.Ref || e.Name == (r.Name ?? "").Trim())) continue;
            var reff = !string.IsNullOrWhiteSpace(r.Ref) && r.Ref.Length <= 20 ? r.Ref.Trim() : await NextRefAsync(org!.Id);
            var c = new ConfigCompany { AccountId = org!.Id, Ref = reff, CreatedBy = me!.FullName ?? me.UserName };
            Apply(c, r);
            db.ConfigCompanies.Add(c);
            existing.Add(new { Ref = reff, Name = c.Name });
            await db.SaveChangesAsync();
            added++;
        }
        return Ok(new { added });
    }
}
