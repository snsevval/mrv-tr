using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Controllers;

/// <summary>
/// THETIS Flag State kaydı: aktivasyondan sonra sistem yöneticisi, kaydolanın bayrak devleti adına yasal yetkisini
/// (yetkili makamlara danışarak) onaylar; onay e-postası "artık giriş yapabilirsiniz" der.
/// </summary>
[ApiController]
[Authorize]
[Route("api/admin/flag-states")]
public class FlagStatesController(UserManager<ApplicationUser> userManager, MrvTrDbContext db,
    MrvTr.Api.Services.EmailSender mail) : ControllerBase
{
    private async Task<IActionResult?> AdminOnly()
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return Unauthorized();
        var org = await db.Organizations.FindAsync(me.OrganizationId);
        return org?.Type == OrganizationType.SistemYonetimi ? null : Forbid();
    }

    [HttpGet]
    public async Task<IActionResult> List()
    {
        if (await AdminOnly() is { } e) return e;
        // yalnız kayıtla gelen (ülkesi belli) bayrak devleti hesapları
        var orgs = await db.Organizations.Where(o => o.Type == OrganizationType.YetkiliIdare && o.Country != null && o.Country != "")
            .OrderBy(o => o.IsApproved).ThenBy(o => o.Name).ToListAsync();
        var ids = orgs.Select(o => o.Id).ToList();
        var users = await db.Users.Where(u => ids.Contains(u.OrganizationId))
            .Select(u => new { u.OrganizationId, u.UserName, u.FullName, u.Email, u.PhoneNumber }).ToListAsync();
        var regs = await db.UserRegistrations.Where(r => r.RegisteringAs == OrganizationType.YetkiliIdare && r.ActivatedAt != null)
            .Select(r => new { r.Email, r.ActivatedAt }).ToListAsync();
        return Ok(new
        {
            flagStates = orgs.Select(o =>
            {
                var u = users.FirstOrDefault(x => x.OrganizationId == o.Id);
                return new
                {
                    o.Id, o.Name, o.Country, o.City, confirmed = o.IsApproved,
                    user = u?.FullName, userName = u?.UserName, email = u?.Email, telephone = u?.PhoneNumber,
                    activatedAt = regs.FirstOrDefault(r => r.Email == u?.Email)?.ActivatedAt,
                };
            }),
        });
    }

    [HttpPost("{id:guid}/confirm")]
    public async Task<IActionResult> Confirm(Guid id)
    {
        if (await AdminOnly() is { } e) return e;
        var org = await db.Organizations.FirstOrDefaultAsync(o => o.Id == id && o.Type == OrganizationType.YetkiliIdare);
        if (org is null) return NotFound();
        if (org.IsApproved) return Ok(new { confirmed = true });
        org.IsApproved = true;
        await db.SaveChangesAsync();
        var admin = await userManager.GetUserAsync(User);
        foreach (var u in await db.Users.Where(x => x.OrganizationId == id).ToListAsync())
            await userManager.AddClaimAsync(u, new System.Security.Claims.Claim(ConfigController.ConfirmedByClaim,
                $"{admin?.FullName ?? admin?.UserName ?? "System Administrator"}|{DateTime.UtcNow:o}"));
        foreach (var u in await db.Users.Where(x => x.OrganizationId == id && x.Email != null).ToListAsync())
            await mail.SendAsync(u.Email!, "[THETIS-MRV] Flag state account confirmed",
                $"<p>Dear {System.Net.WebUtility.HtmlEncode(u.FullName ?? u.UserName ?? "")}</p>"
                + $"<p>System Administrator has confirmed your legal mandate as representative of {System.Net.WebUtility.HtmlEncode(org.Country ?? "")}'s flag(s). "
                + "You can now log in in THETIS MRV.</p><p>This is an automatic email and replies will not be received.</p>");
        return Ok(new { confirmed = true });
    }
}
