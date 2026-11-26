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
