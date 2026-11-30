using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Controllers;

/// <summary>
/// THETIS Config › Companies — şirket hesabının MRV şirketleri sunucuda (önceden tarayıcıda tutuluyordu).
/// Okuma: hesabın tüm kullanıcıları. Yazma: kayıtlı (self register) kullanıcı; "created user" ve salt okuyucu yazamaz.
/// </summary>
[ApiController]
[Authorize]
[Route("api/config/companies")]
public class CompaniesController(UserManager<ApplicationUser> userManager, MrvTrDbContext db) : ControllerBase
{
    public record ContactDto(string? Name, string? Title, string? JobTitle, string? Address, string? Phone, string? Email);
    public record CompanyRequest(string? Ref, string? Nature, string? Number, string? Name, string? Address, string? City, string? Country,
        string? Ppb, string? Registration, string? Logo, ContactDto? Contact);

    private async Task<(ApplicationUser? me, Organization? org, bool canWrite, IActionResult? error)> AccountAsync()
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return (null, null, false, Unauthorized());
        var org = await db.Organizations.FindAsync(me.OrganizationId);
        if (org is null || org.Type != OrganizationType.Sirket) return (me, org, false, Forbid());
        bool created = await db.UserClaims.AnyAsync(c => c.UserId == me.Id && c.ClaimType == ConfigController.ClaimPrefix + "createdBy");
        return (me, org, me.Role != OrgRole.SaltOkuyucu && !created, null);
    }

    private static object Dto(ConfigCompany c) => new
    {
        id = c.Ref, key = c.Id, c.Nature, c.Number, c.Name, c.Address, c.City, c.Country, ppb = c.PrincipalPlaceOfBusiness, c.Registration, c.Logo,
        contact = string.IsNullOrEmpty(c.ContactJson) ? (JsonElement?)null : JsonSerializer.Deserialize<JsonElement>(c.ContactJson),
        c.CreatedBy, c.CreatedAt, c.UpdatedAt,
    };

    private static string? T(string? v, int max) { var t = (v ?? "").Trim(); return t == "" ? null : t.Length > max ? t[..max] : t; }

    private static IActionResult? Validate(CompanyRequest r)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(r.Nature)) missing.Add("Nature");
        if (string.IsNullOrWhiteSpace(r.Name)) missing.Add("Name");
        if (string.IsNullOrWhiteSpace(r.Address)) missing.Add("Address");
        if (string.IsNullOrWhiteSpace(r.City)) missing.Add("City");
        if (string.IsNullOrWhiteSpace(r.Country)) missing.Add("Country");
        if (missing.Count > 0) return new BadRequestObjectResult(new { message = "Please fill in the mandatory fields: " + string.Join(", ", missing) });
        if ((r.Logo ?? "").Length > 400_000) return new BadRequestObjectResult(new { message = "The logo is too large (maximum 300 KB)." });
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

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var (_, org, canWrite, error) = await AccountAsync();
        if (error is not null) return error;
        var list = await db.ConfigCompanies.AsNoTracking().Where(c => c.AccountId == org!.Id).OrderBy(c => c.Name).ToListAsync();
        return Ok(new { canWrite, companies = list.Select(Dto) });
    }

    [HttpPost]
    public async Task<IActionResult> Create(CompanyRequest req)
    {
        var (me, org, canWrite, error) = await AccountAsync();
        if (error is not null) return error;
        if (!canWrite) return StatusCode(403, new { message = "Only self-registered users can manage companies." });
        if (Validate(req) is { } bad) return bad;
        var c = new ConfigCompany { AccountId = org!.Id, Ref = await NextRefAsync(org.Id), CreatedBy = me!.FullName ?? me.UserName };
        Apply(c, req);
        db.ConfigCompanies.Add(c);
        await db.SaveChangesAsync();
        return Ok(Dto(c));
    }

    [HttpPut("{companyRef}")]
    public async Task<IActionResult> Update(string companyRef, CompanyRequest req)
    {
        var (_, org, canWrite, error) = await AccountAsync();
        if (error is not null) return error;
        if (!canWrite) return StatusCode(403, new { message = "Only self-registered users can manage companies." });
        if (Validate(req) is { } bad) return bad;
        var c = await db.ConfigCompanies.FirstOrDefaultAsync(x => x.AccountId == org!.Id && x.Ref == companyRef);
        if (c is null) return NotFound();
        Apply(c, req);
        await db.SaveChangesAsync();
        return Ok(Dto(c));
    }

    [HttpDelete("{companyRef}")]
    public async Task<IActionResult> Delete(string companyRef)
    {
        var (_, org, canWrite, error) = await AccountAsync();
        if (error is not null) return error;
        if (!canWrite) return StatusCode(403, new { message = "Only self-registered users can manage companies." });
        var c = await db.ConfigCompanies.FirstOrDefaultAsync(x => x.AccountId == org!.Id && x.Ref == companyRef);
        if (c is null) return NotFound();
        // kurulmuş / bekleyen ortaklığı olan şirket silinemez
        if (await db.VerifierPartnerships.AnyAsync(p => p.CompanyId == org!.Id && p.CompanyRef == companyRef
                && (p.Status == PartnershipStatus.Pending || p.Status == PartnershipStatus.Established)))
            return Conflict(new { message = "The company has active verifier partnerships and cannot be deleted." });
        db.StoredDocuments.RemoveRange(db.StoredDocuments.Where(d => d.OrgId == org!.Id && d.OwnerType == "company" && d.OwnerKey == companyRef));
        db.ConfigCompanies.Remove(c);
        await db.SaveChangesAsync();
        return Ok(new { deleted = true });
    }

    /// <summary>Tarayıcıda (eski sürüm) tutulan şirketlerin sunucuya aktarımı: Company ID (Ref) korunur, var olanlar atlanır.</summary>
    [HttpPost("import")]
    public async Task<IActionResult> Import(List<CompanyRequest> list)
    {
        var (me, org, canWrite, error) = await AccountAsync();
        if (error is not null) return error;
        if (!canWrite) return StatusCode(403, new { message = "Only self-registered users can manage companies." });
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

/// <summary>
/// Belgeler (Config › Companies › Documents, Config › Verifiers › Documents): dosya sunucuda saklanır, en fazla 10 MB.
/// Sahip: "company" + şirket Ref'i (şirket hesabı) · "verifier" + doğrulayıcı kurum Id'si (doğrulayıcı hesabı).
/// </summary>
[ApiController]
[Authorize]
[Route("api/documents")]
public class DocumentsController(UserManager<ApplicationUser> userManager, MrvTrDbContext db) : ControllerBase
{
    private const long MaxSize = 10 * 1024 * 1024;

    private async Task<(ApplicationUser? me, Organization? org, IActionResult? error)> OwnerAsync(string ownerType, string owner, bool write)
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return (null, null, Unauthorized());
        var org = await db.Organizations.FindAsync(me.OrganizationId);
        if (org is null) return (me, null, Forbid());
        if (write && me.Role == OrgRole.SaltOkuyucu) return (me, org, Forbid());
        bool ok = ownerType switch
        {
            "company" => org.Type == OrganizationType.Sirket && await db.ConfigCompanies.AnyAsync(c => c.AccountId == org.Id && c.Ref == owner),
            "verifier" => org.Type == OrganizationType.Dogrulayici && Guid.TryParse(owner, out var vid)
                && await ConfigController.VerifierCompanies(db, org.Id).AnyAsync(o => o.Id == vid),
            _ => false,
        };
        return ok ? (me, org, null) : (me, org, NotFound());
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string ownerType, [FromQuery] string owner)
    {
        var (_, org, error) = await OwnerAsync(ownerType, owner, false);
        if (error is not null) return error;
        var docs = await db.StoredDocuments.AsNoTracking()
            .Where(d => d.OrgId == org!.Id && d.OwnerType == ownerType && d.OwnerKey == owner).OrderBy(d => d.UploadedAt)
            .Select(d => new { d.Id, name = d.FileName, at = d.UploadedAt, by = d.UploadedBy, d.Size }).ToListAsync();
        return Ok(new { documents = docs });
    }

    [HttpPost]
    [RequestSizeLimit(MaxSize + 1024 * 1024)]
    public async Task<IActionResult> Upload([FromForm] string ownerType, [FromForm] string owner, IFormFile? file)
    {
        var (me, org, error) = await OwnerAsync(ownerType, owner, true);
        if (error is not null) return error;
        if (file is null || file.Length == 0) return BadRequest(new { message = "Please select a file." });
        if (file.Length > MaxSize) return BadRequest(new { message = "The document is too large (maximum 10 MB)." });
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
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

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Download(Guid id)
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return Unauthorized();
        var d = await db.StoredDocuments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.OrgId == me.OrganizationId);
        return d is null ? NotFound() : File(d.Content, d.ContentType, d.FileName);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return Unauthorized();
        if (me.Role == OrgRole.SaltOkuyucu) return Forbid();
        var d = await db.StoredDocuments.FirstOrDefaultAsync(x => x.Id == id && x.OrgId == me.OrganizationId);
        if (d is null) return NotFound();
        db.StoredDocuments.Remove(d);
        await db.SaveChangesAsync();
        return Ok(new { deleted = true });
    }
}
