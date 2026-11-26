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
    string Address, string City, string Country, string? Website, DateOnly? ExpiryDate);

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
        await userManager.AddClaimsAsync(user, claims);
        return Created($"/api/config/users/{user.Id}", new { user.Id, userName = user.UserName });
    }
}
