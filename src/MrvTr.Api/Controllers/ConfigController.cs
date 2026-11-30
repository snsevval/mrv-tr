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
    string Address, string City, string Country, string? Website, DateOnly? ExpiryDate, int[]? Notifications = null);

public record UpdateUserRequest(
    string FullName, string? Password, string Email, string Telephone,
    string Address, string City, string Country, string? Website, DateOnly? ExpiryDate, int[]? Notifications);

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

    // ---- Config > Verifiers (THETIS "Add a new Verifier"): doğrulayıcı kurum künyesi ----
    public record VerifierDetailsRequest(string? Number, string? Name, string? Address, string? City, string? Country,
        string? PrincipalPlaceOfBusiness, string? Logo);

    [HttpGet("verifiers")]
    public async Task<IActionResult> Verifiers()
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return Unauthorized();
        var org = await db.Organizations.FindAsync(me.OrganizationId);
        if (org is null || org.Type != OrganizationType.Dogrulayici) return Forbid();
        var canEdit = me.Role == OrgRole.KurumYoneticisi;
        if (string.IsNullOrWhiteSpace(org.PrincipalPlaceOfBusiness))
            return Ok(new { canEdit, verifiers = Array.Empty<object>() });
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var partners = await db.VerifierPartnerships.CountAsync(p => p.VerifierId == org.Id && p.Status == PartnershipStatus.Established);
        var ships = await db.VerifierAssignments
            .Where(a => a.VerifierId == org.Id && a.StartDate <= today && (a.EndDate == null || a.EndDate > today))
            .Select(a => a.ShipId).Distinct().CountAsync();
        var registeredBy = await db.Users.Where(u => u.OrganizationId == org.Id && u.Role == OrgRole.KurumYoneticisi)
            .OrderBy(u => u.UserName).Select(u => u.FullName).FirstOrDefaultAsync();
        var accredited = !string.IsNullOrWhiteSpace(org.Nab) && !string.IsNullOrWhiteSpace(org.AccreditationNumber);
        return Ok(new
        {
            canEdit,
            verifiers = new[] { new {
                id = org.Id, number = org.ImoCompanyNumber, name = org.Name, address = org.Address, city = org.City, country = org.Country,
                principalPlaceOfBusiness = org.PrincipalPlaceOfBusiness, logo = org.Logo, registeredBy,
                accreditationBody = accredited ? org.Nab : null, accreditationNumber = accredited ? org.AccreditationNumber : null,
                companiesPartnerships = partners, shipsUnderAssessment = ships, accredited,
            } },
        });
    }

    [HttpPut("verifiers")]
    public async Task<IActionResult> SaveVerifier(VerifierDetailsRequest req)
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return Unauthorized();
        var org = await db.Organizations.FindAsync(me.OrganizationId);
        if (org is null || org.Type != OrganizationType.Dogrulayici || me.Role != OrgRole.KurumYoneticisi) return Forbid();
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
        var logo = string.IsNullOrEmpty(req.Logo) ? null : req.Logo;
        if (logo is not null && (logo.Length > 400_000
            || !System.Text.RegularExpressions.Regex.IsMatch(logo, "^data:image/(png|jpeg|gif);base64,[A-Za-z0-9+/=]+$")))
            return UnprocessableEntity(new { message = "The logo must be a PNG, JPEG or GIF image of at most 280 KB." });

        org.ImoCompanyNumber = T(req.Number) == "" ? null : T(req.Number);
        org.Name = T(req.Name); org.Address = T(req.Address); org.City = T(req.City); org.Country = T(req.Country);
        org.PrincipalPlaceOfBusiness = T(req.PrincipalPlaceOfBusiness); org.Logo = logo;
        await db.SaveChangesAsync();
        return Ok(new { message = "The verifier details have been saved." });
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
        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        return Ok(new
        {
            canManage = me.Role == OrgRole.KurumYoneticisi && Claim(me.Id, ClaimPrefix + "createdBy") is null,
            users = users.Select(u =>
            {
                var expiry = Claim(u.Id, ExpiryClaim);
                return new
                {
                    u.Id, userName = u.UserName, name = u.FullName, email = u.Email,
                    lastLogin = Claim(u.Id, LastLoginClaim), expiryDate = expiry,
                    status = expiry is not null && string.CompareOrdinal(expiry, today) < 0 ? "Inactive" : "Active",
                    created = Claim(u.Id, ClaimPrefix + "createdBy") is not null,
                    createdAt = Claim(u.Id, CreatedAtClaim), telephone = u.PhoneNumber,
                    address = Claim(u.Id, ClaimPrefix + "address"), city = Claim(u.Id, ClaimPrefix + "city"),
                    country = Claim(u.Id, ClaimPrefix + "country"), website = Claim(u.Id, ClaimPrefix + "website"),
                    notifications = (Claim(u.Id, NotificationsClaim) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse),
                    editable = u.Id == me.Id || (me.Role == OrgRole.KurumYoneticisi && Claim(me.Id, ClaimPrefix + "createdBy") is null),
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
            new(ClaimPrefix + "city", req.City.Trim()), new(ClaimPrefix + "country", req.Country.Trim()),
            new(ClaimPrefix + "mustChangePassword", "true"),
        };
        if (!string.IsNullOrWhiteSpace(req.Website)) claims.Add(new(ClaimPrefix + "website", req.Website.Trim()));
        if (req.ExpiryDate is { } expiry) claims.Add(new(ExpiryClaim, expiry.ToString("yyyy-MM-dd")));
        claims.Add(new(CreatedAtClaim, DateTime.UtcNow.ToString("o")));
        if (req.Notifications is { Length: > 0 } n) claims.Add(new(NotificationsClaim, string.Join(',', n)));
        await userManager.AddClaimsAsync(user, claims);
        return Created($"/api/config/users/{user.Id}", new { user.Id, userName = user.UserName });
    }

    // Edit User (THETIS): kurum yöneticisi kurumundaki herkesi, "created user" yalnız kendini düzenler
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
        async Task Set(string type, string? value)
        {
            var old = existing.FirstOrDefault(c => c.Type == type);
            if (old is not null) await userManager.RemoveClaimAsync(user, old);
            if (!string.IsNullOrWhiteSpace(value)) await userManager.AddClaimAsync(user, new Claim(type, value.Trim()));
        }
        await Set(ClaimPrefix + "address", req.Address); await Set(ClaimPrefix + "city", req.City);
        await Set(ClaimPrefix + "country", req.Country); await Set(ClaimPrefix + "website", req.Website);
        if (!selfRegistered) await Set(ExpiryClaim, req.ExpiryDate?.ToString("yyyy-MM-dd"));
        await Set(NotificationsClaim, req.Notifications is { Length: > 0 } n ? string.Join(',', n) : null);
        return Ok(new { user.Id, saved = true });
    }
}
