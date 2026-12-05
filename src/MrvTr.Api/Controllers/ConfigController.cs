using MrvTr.Infrastructure.Email;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Controllers;

public record AddUserRequest(
    string UserName, string FullName, string Password, string Email, string Telephone,
    string Address, string City, string Country, string? Website, DateOnly? ExpiryDate, int[]? Notifications = null, string[]? Flags = null);

public record UpdateUserRequest(
    string FullName, string? Password, string Email, string Telephone,
    string Address, string City, string Country, string? Website, DateOnly? ExpiryDate, int[]? Notifications, string[]? Flags = null);

/// <summary>
/// Config > Users (THETIS): kendi kaydolmuş (kurum yöneticisi) kullanıcı, kurumu adına çalışacak
/// "created user" ekler. Ek profil alanları şema değişmeden Identity claim'lerinde tutulur.
/// </summary>
[ApiController]
[Authorize]
[Route("api/config")]
public class ConfigController(UserManager<ApplicationUser> userManager, MrvTrDbContext db) : ControllerBase
{
    public const string ClaimPrefix = "mrv:";
    public const string LastLoginClaim = ClaimPrefix + "lastLogin";
    public const string ExpiryClaim = ClaimPrefix + "expiry";
    public const string NotificationsClaim = ClaimPrefix + "notifications";
    public const string CreatedAtClaim = ClaimPrefix + "createdAt";
    public const string MustChangePasswordClaim = ClaimPrefix + "mustChangePassword";
    // THETIS Flag State: oluşturulan kullanıcının izleyebileceği bayraklar ("|" ile) · kayıtlı kullanıcının onay kaydı ("ad|zaman")
    public const string FlagsClaim = ClaimPrefix + "flags";
    public const string ConfirmedByClaim = ClaimPrefix + "confirmedBy";
    /// <summary>Bayrak devleti hesabı sistem yöneticisince askıya alındı (H46).</summary>
    public const string SuspendedClaim = ClaimPrefix + "suspended";
    /// <summary>E2: kurum yöneticisinin pasifleştirdiği kullanıcı ("zaman|yapan"); kayıt silinmez, giriş yapamaz, e-posta almaz.</summary>
    public const string DeactivatedClaim = MrvTr.Infrastructure.Email.EmailSender.DeactivatedClaim;

    private async Task<Organization?> FlagOrg(ApplicationUser me)
    {
        var org = await db.Organizations.FindAsync(me.OrganizationId);
        return org is { Type: OrganizationType.YetkiliIdare } && !string.IsNullOrWhiteSpace(org.Country) ? org : null;
    }

    /// <summary>Bayrak devleti kullanıcısının bayrakları: oluşturulan kullanıcıya atananlar, kayıtlı kullanıcıya ülkenin tümü.</summary>
    public static string[] UserFlags(string? country, string? flagsClaim, bool created) =>
        created ? (flagsClaim ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries) : MrvTr.Api.Services.FlagRegistry.For(country);

    private static (string[]? flags, string? error) CheckFlags(Organization org, string[]? requested)
    {
        var allowed = MrvTr.Api.Services.FlagRegistry.For(org.Country);
        var flags = (requested ?? []).Select(f => f.Trim()).Where(f => f != "").Distinct().ToArray();
        if (flags.Length == 0) return (null, "Please fill in the mandatory fields: Flags");
        if (flags.Any(f => !allowed.Contains(f))) return (null, "You can only appoint flags of your country.");
        return (flags, null);
    }

    // ---- Config > Verifiers (THETIS "Add a new Verifier"): doğrulayıcı kurum künyesi ----
    public record VerifierDetailsRequest(string? Number, string? Name, string? Address, string? City, string? Country,
        string? PrincipalPlaceOfBusiness, string? Logo);

    /// <summary>Hesabın doğrulayıcı kurumları: künyesi girilmiş hesap kurumu (eski / tohum) + hesaba bağlı eklenen kurumlar.</summary>
    internal static IQueryable<Organization> VerifierCompanies(MrvTrDbContext db, Guid accountId) =>
        db.Organizations.Where(o => o.Type == OrganizationType.Dogrulayici && (o.ParentOrganizationId == accountId
            || (o.Id == accountId && o.PrincipalPlaceOfBusiness != null && o.PrincipalPlaceOfBusiness != "")));

    private async Task<(ApplicationUser? me, Organization? org, IActionResult? error)> VerifierAccountAsync(bool edit)
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return (null, null, Unauthorized());
        var org = await db.Organizations.FindAsync(me.OrganizationId);
        if (org is null || org.Type != OrganizationType.Dogrulayici || (edit && me.Role != OrgRole.KurumYoneticisi)) return (me, org, Forbid());
        return (me, org, null);
    }

    [HttpGet("verifiers")]
    public async Task<IActionResult> Verifiers()
    {
        var (me, org, error) = await VerifierAccountAsync(false);
        if (error is not null) return error;
        var today = TurkeyTime.Today;
        // THETIS "Registered by": Ad (e-posta)
        var registeredBy = await db.Users.Where(u => u.OrganizationId == org!.Id && u.Role == OrgRole.KurumYoneticisi)
            .OrderBy(u => u.UserName).Select(u => u.FullName + (u.Email != null && u.Email != "" ? " (" + u.Email + ")" : "")).FirstOrDefaultAsync();
        var list = await VerifierCompanies(db, org!.Id).OrderBy(o => o.Name).Select(o => new
        {
            id = o.Id, number = o.ImoCompanyNumber, name = o.Name, address = o.Address, city = o.City, country = o.Country,
            principalPlaceOfBusiness = o.PrincipalPlaceOfBusiness, logo = o.Logo, nab = o.Nab, accNo = o.AccreditationNumber,
            accStatus = db.VerifierAccreditations.Where(a => a.VerifierId == o.Id && a.IsActive).Select(a => a.Status).FirstOrDefault(),
            companiesPartnerships = db.VerifierPartnerships.Count(p => p.VerifierId == o.Id && p.Status == PartnershipStatus.Established),
            shipsUnderAssessment = db.VerifierAssignments.Where(a => a.VerifierId == o.Id && a.StartDate <= today
                && (a.EndDate == null || a.EndDate > today)).Select(a => a.ShipId).Distinct().Count(),
        }).ToListAsync();
        return Ok(new
        {
            canEdit = me!.Role == OrgRole.KurumYoneticisi,
            verifiers = list.Select(v =>
            {
                // Accredited by EU NAB: etkin akreditasyon Accredited; başlıktaki "Accreditation body" Accredited / Pending iken
                var accredited = v.accStatus == AccreditationStatus.Accredited;
                return new
                {
                    v.id, v.number, v.name, v.address, v.city, v.country, v.principalPlaceOfBusiness, v.logo, registeredBy,
                    accreditationBody = v.nab, accreditationNumber = v.accNo, accreditationStatus = v.accStatus?.ToString(),
                    v.companiesPartnerships, v.shipsUnderAssessment, accredited,
                };
            }),
        });
    }

    private IActionResult? ValidateVerifier(VerifierDetailsRequest req)
    {
        string T(string? v) => (v ?? "").Trim();
        var missing = new List<string>();
        if (T(req.Name) == "") missing.Add("Name");
        if (T(req.Address) == "") missing.Add("Address");
        if (T(req.City) == "") missing.Add("City");
        if (T(req.Country) == "") missing.Add("Country");
        if (T(req.PrincipalPlaceOfBusiness) == "") missing.Add("Principal place of business");
        if (missing.Count > 0)
            return UnprocessableEntity(new { message = $"Please fill in the mandatory fields: {string.Join(", ", missing)}." });
        if (T(req.Number).Length > 20 || T(req.Name).Length > 200 || T(req.Address).Length > 500 || T(req.City).Length > 200
            || T(req.Country).Length > 100 || T(req.PrincipalPlaceOfBusiness).Length > 200)
            return UnprocessableEntity(new { message = "One or more fields are too long." });
        if (!string.IsNullOrEmpty(req.Logo) && (req.Logo.Length > 400_000
            || !System.Text.RegularExpressions.Regex.IsMatch(req.Logo, "^data:image/(png|jpeg|gif);base64,[A-Za-z0-9+/=]+$")))
            return UnprocessableEntity(new { message = "The logo must be a PNG, JPEG or GIF image of at most 280 KB." });
        return null;
    }

    private static void ApplyVerifier(Organization o, VerifierDetailsRequest req)
    {
        string T(string? v) => (v ?? "").Trim();
        o.ImoCompanyNumber = T(req.Number) == "" ? null : T(req.Number);
        o.Name = T(req.Name); o.Address = T(req.Address); o.City = T(req.City); o.Country = T(req.Country);
        o.PrincipalPlaceOfBusiness = T(req.PrincipalPlaceOfBusiness); o.Logo = string.IsNullOrEmpty(req.Logo) ? null : req.Logo;
    }

    // Add Verifier → hesaba bağlı yeni doğrulayıcı kurumu (bir hesap birden fazla tanımlayabilir)
    [HttpPost("verifiers")]
    public async Task<IActionResult> AddVerifier(VerifierDetailsRequest req)
    {
        var (_, org, error) = await VerifierAccountAsync(true);
        if (error is not null) return error;
        if (ValidateVerifier(req) is { } bad) return bad;
        var v = new Organization { Type = OrganizationType.Dogrulayici, ParentOrganizationId = org!.Id, IsApproved = false };
        ApplyVerifier(v, req);
        db.Organizations.Add(v);
        await db.SaveChangesAsync();
        return Ok(new { id = v.Id, message = "The verifier has been saved." });
    }

    [HttpPut("verifiers/{id:guid}")]
    public async Task<IActionResult> SaveVerifier(Guid id, VerifierDetailsRequest req)
    {
        var (_, org, error) = await VerifierAccountAsync(true);
        if (error is not null) return error;
        var v = await VerifierCompanies(db, org!.Id).FirstOrDefaultAsync(o => o.Id == id);
        if (v is null) return NotFound();
        if (ValidateVerifier(req) is { } bad) return bad;
        ApplyVerifier(v, req);
        await db.SaveChangesAsync();
        return Ok(new { id = v.Id, message = "The verifier has been saved." });
    }

    [HttpGet("users")]
    public async Task<IActionResult> Users()
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return Unauthorized();
        var users = await db.Users.AsNoTracking().Where(u => u.OrganizationId == me.OrganizationId)
            .OrderBy(u => u.FullName).ToListAsync();
        var ids = users.Select(u => u.Id).ToList();
        var claims = await db.UserClaims.AsNoTracking()
            .Where(c => ids.Contains(c.UserId) && c.ClaimType!.StartsWith(ClaimPrefix)).ToListAsync();
        string? Claim(string id, string type) => claims.FirstOrDefault(c => c.UserId == id && c.ClaimType == type)?.ClaimValue;
        var today = TurkeyTime.Today.ToString("yyyy-MM-dd");
        var flagOrg = await FlagOrg(me);
        // kayıtlı (self register) kullanıcının oluşturulma tarihi = hesabın aktive edildiği an
        var emails = users.Select(u => u.Email).ToList();
        var activated = await db.UserRegistrations.AsNoTracking().Where(r => r.ActivatedAt != null && emails.Contains(r.Email))
            .Select(r => new { r.Email, r.ActivatedAt }).ToListAsync();
        return Ok(new
        {
            canManage = me.Role == OrgRole.KurumYoneticisi && Claim(me.Id, ClaimPrefix + "createdBy") is null,
            availableFlags = flagOrg is null ? null : MrvTr.Api.Services.FlagRegistry.For(flagOrg.Country),
            users = users.Select(u =>
            {
                var expiry = Claim(u.Id, ExpiryClaim);
                return new
                {
                    u.Id, userName = u.UserName, name = u.FullName, email = u.Email,
                    lastLogin = Claim(u.Id, LastLoginClaim), expiryDate = expiry,
                    status = Claim(u.Id, DeactivatedClaim) is not null || (expiry is not null && string.CompareOrdinal(expiry, today) < 0) ? "Inactive" : "Active",
                    deactivated = Claim(u.Id, DeactivatedClaim)?.Split('|') is [var dAt, var dBy] ? new { at = dAt, by = dBy } : null,
                    created = Claim(u.Id, ClaimPrefix + "createdBy") is not null,
                    createdAt = Claim(u.Id, CreatedAtClaim) ?? activated.FirstOrDefault(r => r.Email == u.Email)?.ActivatedAt?.ToString("o"), telephone = u.PhoneNumber,
                    address = Claim(u.Id, ClaimPrefix + "address"), city = Claim(u.Id, ClaimPrefix + "city"),
                    country = Claim(u.Id, ClaimPrefix + "country"), website = Claim(u.Id, ClaimPrefix + "website"),
                    notifications = (Claim(u.Id, NotificationsClaim) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse),
                    editable = u.Id == me.Id || (me.Role == OrgRole.KurumYoneticisi && Claim(me.Id, ClaimPrefix + "createdBy") is null),
                    flags = flagOrg is null ? null : UserFlags(flagOrg.Country, Claim(u.Id, FlagsClaim), Claim(u.Id, ClaimPrefix + "createdBy") is not null),
                    confirmedBy = Claim(u.Id, ConfirmedByClaim)?.Split('|') is [var by, var at] ? new { by, at } : null,
                };
            }),
        });
    }

    [HttpPost("users")]
    public async Task<IActionResult> AddUser(AddUserRequest req)
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return Unauthorized();
        // Yalnız kendi kaydolmuş (kurum yöneticisi, kendisi "created user" olmayan) kullanıcı ekleyebilir
        var myClaims = await userManager.GetClaimsAsync(me);
        if (me.Role != OrgRole.KurumYoneticisi || myClaims.Any(c => c.Type == ClaimPrefix + "createdBy"))
            return StatusCode(403, new { message = "Only self-registered users can add users." });

        var missing = new[] { (req.UserName, "Username"), (req.FullName, "Name"), (req.Password, "Password"), (req.Email, "Email"),
            (req.Telephone, "Telephone"), (req.Address, "Address"), (req.City, "City"), (req.Country, "Country") }
            .Where(x => string.IsNullOrWhiteSpace(x.Item1)).Select(x => x.Item2).ToList();
        if (missing.Count > 0) return BadRequest(new { message = "Please fill in the mandatory fields: " + string.Join(", ", missing) });
        if (await userManager.FindByNameAsync(req.UserName.Trim()) is not null)
            return Conflict(new { message = "This username is already in use." });
        // THETIS Flag State: ülke sabit (kayıtlı kullanıcınınki); Flags * zorunlu — kullanıcı My Fleet'te yalnız bu bayrakları görür
        var flagOrg = await FlagOrg(me);
        string[]? flags = null;
        if (flagOrg is not null)
        {
            (flags, var flagError) = CheckFlags(flagOrg, req.Flags);
            if (flagError is not null) return BadRequest(new { message = flagError });
        }

        var user = new ApplicationUser
        {
            UserName = req.UserName.Trim(), FullName = req.FullName.Trim(), Email = req.Email.Trim(), EmailConfirmed = true,
            PhoneNumber = req.Telephone.Trim(), OrganizationId = me.OrganizationId, Role = OrgRole.Hazirlayici,
        };
        var result = await userManager.CreateAsync(user, req.Password);
        if (!result.Succeeded)
            return BadRequest(new { message = string.Join(" ", result.Errors.Select(e => e.Description)) });

        var claims = new List<Claim>
        {
            new(ClaimPrefix + "createdBy", me.Id), new(ClaimPrefix + "address", req.Address.Trim()),
            new(ClaimPrefix + "city", req.City.Trim()), new(ClaimPrefix + "country", flagOrg?.Country ?? req.Country.Trim()),
            new(MustChangePasswordClaim, "true"),
        };
        if (flags is not null) claims.Add(new(FlagsClaim, string.Join('|', flags)));
        if (!string.IsNullOrWhiteSpace(req.Website)) claims.Add(new(ClaimPrefix + "website", req.Website.Trim()));
        if (req.ExpiryDate is { } expiry) claims.Add(new(ExpiryClaim, expiry.ToString("yyyy-MM-dd")));
        claims.Add(new(CreatedAtClaim, DateTime.UtcNow.ToString("o")));
        if (req.Notifications is { Length: > 0 } n) claims.Add(new(NotificationsClaim, string.Join(',', n)));
        await userManager.AddClaimsAsync(user, claims);
        return Created($"/api/config/users/{user.Id}", new { user.Id, userName = user.UserName });
    }

    // Edit User (THETIS): kurum yöneticisi kurumundaki herkesi, "created user" yalnız kendini düzenler
    /// <summary>E2: kurum yöneticisi kendi kurumundaki kullanıcıyı pasifleştirir (kendini değil); açık oturumu düşer.</summary>
    [HttpPost("users/{id}/deactivate")]
    public Task<IActionResult> DeactivateUser(string id) => SetUserActive(id, false);

    [HttpPost("users/{id}/reactivate")]
    public Task<IActionResult> ReactivateUser(string id) => SetUserActive(id, true);

    private async Task<IActionResult> SetUserActive(string id, bool active)
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return Unauthorized();
        var user = await userManager.FindByIdAsync(id);
        if (user is null || user.OrganizationId != me.OrganizationId) return NotFound();
        var myClaims = await userManager.GetClaimsAsync(me);
        if (me.Role != OrgRole.KurumYoneticisi || myClaims.Any(c => c.Type == ClaimPrefix + "createdBy"))
            return StatusCode(403, new { message = "Only the administrator of your organisation can deactivate users." });
        if (user.Id == me.Id) return Conflict(new { message = "You cannot deactivate your own account." });
        var claims = await userManager.GetClaimsAsync(user);
        var current = claims.FirstOrDefault(c => c.Type == DeactivatedClaim);
        if (!active)
        {
            if (current is not null) return Conflict(new { message = "The user is already deactivated." });
            await userManager.AddClaimAsync(user, new Claim(DeactivatedClaim, $"{DateTime.UtcNow:o}|{me.FullName ?? me.UserName}"));
            await userManager.UpdateSecurityStampAsync(user);   // açık oturum düşer
        }
        else
        {
            if (current is null) return Conflict(new { message = "The user is not deactivated." });
            await userManager.RemoveClaimAsync(user, current);
        }
        return Ok(new { status = active ? "Active" : "Inactive" });
    }

    [HttpPut("users/{id}")]
    public async Task<IActionResult> UpdateUser(string id, UpdateUserRequest req)
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return Unauthorized();
        var user = await userManager.FindByIdAsync(id);
        if (user is null || user.OrganizationId != me.OrganizationId) return NotFound();
        var myClaims = await userManager.GetClaimsAsync(me);
        bool admin = me.Role == OrgRole.KurumYoneticisi && !myClaims.Any(c => c.Type == ClaimPrefix + "createdBy");
        if (user.Id != me.Id && !admin) return StatusCode(403, new { message = "You can only edit your own record." });

        var missing = new[] { (req.FullName, "Name"), (req.Email, "Email"), (req.Telephone, "Telephone"),
            (req.Address, "Address"), (req.City, "City"), (req.Country, "Country") }
            .Where(x => string.IsNullOrWhiteSpace(x.Item1)).Select(x => x.Item2).ToList();
        if (missing.Count > 0) return BadRequest(new { message = "Please fill in the mandatory fields: " + string.Join(", ", missing) });

        user.FullName = req.FullName.Trim(); user.Email = req.Email.Trim(); user.PhoneNumber = req.Telephone.Trim();
        var update = await userManager.UpdateAsync(user);
        if (!update.Succeeded) return BadRequest(new { message = string.Join(" ", update.Errors.Select(e => e.Description)) });
        if (!string.IsNullOrEmpty(req.Password))
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            var reset = await userManager.ResetPasswordAsync(user, token, req.Password);
            if (!reset.Succeeded) return BadRequest(new { message = string.Join(" ", reset.Errors.Select(e => e.Description)) });
        }

        var existing = await userManager.GetClaimsAsync(user);
        bool selfRegistered = !existing.Any(c => c.Type == ClaimPrefix + "createdBy");
        var flagOrg = await FlagOrg(me);
        string[]? flags = null;
        // bayrakları yalnız kayıtlı kullanıcı, oluşturduğu kullanıcılar için değiştirir (kayıtlı kullanıcı ülkenin tüm bayraklarını temsil eder)
        if (flagOrg is not null && !selfRegistered && admin)
        {
            (flags, var flagError) = CheckFlags(flagOrg, req.Flags);
            if (flagError is not null) return BadRequest(new { message = flagError });
        }
        async Task Set(string type, string? value)
        {
            var old = existing.FirstOrDefault(c => c.Type == type);
            if (old is not null) await userManager.RemoveClaimAsync(user, old);
            if (!string.IsNullOrWhiteSpace(value)) await userManager.AddClaimAsync(user, new Claim(type, value.Trim()));
        }
        await Set(ClaimPrefix + "address", req.Address); await Set(ClaimPrefix + "city", req.City);
        await Set(ClaimPrefix + "country", flagOrg?.Country ?? req.Country); await Set(ClaimPrefix + "website", req.Website);
        if (flags is not null) await Set(FlagsClaim, string.Join('|', flags));
        if (!selfRegistered) await Set(ExpiryClaim, req.ExpiryDate?.ToString("yyyy-MM-dd"));
        await Set(NotificationsClaim, req.Notifications is { Length: > 0 } n ? string.Join(',', n) : null);
        return Ok(new { user.Id, saved = true });
    }
}
