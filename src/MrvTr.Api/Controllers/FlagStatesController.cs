using MrvTr.Application.Messaging;
using MrvTr.Infrastructure.Email;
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
    MrvTr.Infrastructure.Email.EmailSender mail, MrvTr.Application.Messaging.MessageBoard board) : ControllerBase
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
            .Select(u => new { u.Id, u.OrganizationId, u.UserName, u.FullName, u.Email, u.PhoneNumber }).ToListAsync();
        var userIds = users.Select(u => u.Id).ToList();
        var suspended = await db.UserClaims.Where(c => userIds.Contains(c.UserId) && c.ClaimType == ConfigController.SuspendedClaim)
            .Select(c => c.UserId).ToListAsync();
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
                    // H46: Pending (onay bekliyor) · Confirmed · Suspended
                    status = o.IsApproved ? "Confirmed" : users.Any(x => x.OrganizationId == o.Id && suspended.Contains(x.Id)) ? "Suspended" : "Pending",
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
            await mail.SendAsync(u.Email!, new("[MRV-TR] Flag state account confirmed", "[MRV-TR] Bayrak Devleti hesabı onaylandı"),
                MrvTr.Infrastructure.Email.EmailSender.Dear(u.FullName ?? u.UserName)
                + new MrvTr.Infrastructure.Email.EmailSender.L(
                    $"<p>System Administrator has confirmed your legal mandate as representative of {System.Net.WebUtility.HtmlEncode(org.Country ?? "")}'s flag(s). You can now log in in MRV-TR.</p>",
                    $"<p>Sistem Yöneticisi, {System.Net.WebUtility.HtmlEncode(org.Country ?? "")} bayrağının temsilcisi olarak yasal yetkinizi onayladı. Artık MRV-TR'ye giriş yapabilirsiniz.</p>")
                + MrvTr.Infrastructure.Email.EmailSender.NoReply);
        await board.ToOrganizationAsync(id, MessageLevel.Info, $"The System Administrator has confirmed your legal mandate as representative of {org.Country}'s flag(s).");
        return Ok(new { confirmed = true });
    }

    private async Task<Organization?> FlagOrg(Guid id) =>
        await db.Organizations.FirstOrDefaultAsync(o => o.Id == id && o.Type == OrganizationType.YetkiliIdare && o.Country != null && o.Country != "");

    private async Task Notify(Guid orgId, MrvTr.Infrastructure.Email.EmailSender.L subject, MrvTr.Infrastructure.Email.EmailSender.L body)
    {
        foreach (var u in await db.Users.Where(x => x.OrganizationId == orgId && x.Email != null).ToListAsync())
            await mail.SendAsync(u.Email!, subject, MrvTr.Infrastructure.Email.EmailSender.Dear(u.FullName ?? u.UserName) + body + MrvTr.Infrastructure.Email.EmailSender.NoReply);
    }

    private async Task<bool> IsSuspended(Guid orgId)
    {
        var ids = await db.Users.Where(x => x.OrganizationId == orgId).Select(x => x.Id).ToListAsync();
        return await db.UserClaims.AnyAsync(c => ids.Contains(c.UserId) && c.ClaimType == ConfigController.SuspendedClaim);
    }

    /// <summary>H46: onay bekleyen başvuruyu reddet — hesap silinir, ülke yeniden başvuruya açılır.</summary>
    [HttpPost("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id)
    {
        if (await AdminOnly() is { } e) return e;
        var org = await FlagOrg(id);
        if (org is null) return NotFound();
        if (org.IsApproved || await IsSuspended(id))
            return Conflict(new { message = "Only applications pending confirmation can be rejected. Suspend a confirmed account instead." });
        await Notify(id, new("[MRV-TR] Flag state account not confirmed", "[MRV-TR] Bayrak Devleti hesabı onaylanmadı"),
            new($"<p>System Administrator could not confirm your legal mandate as representative of {System.Net.WebUtility.HtmlEncode(org.Country ?? "")}'s flag(s). "
                + "Your registration has been rejected and the account removed.</p>",
                $"<p>Sistem Yöneticisi, {System.Net.WebUtility.HtmlEncode(org.Country ?? "")} bayrağının temsilcisi olarak yasal yetkinizi onaylayamadı. "
                + "Kaydınız reddedildi ve hesabınız silindi.</p>"));
        foreach (var u in await db.Users.Where(x => x.OrganizationId == id).ToListAsync()) await userManager.DeleteAsync(u);
        db.Organizations.Remove(org);
        await db.SaveChangesAsync();
        return Ok(new { rejected = true });
    }

    /// <summary>H46: onaylı hesabı askıya al — giriş ve veri erişimi hemen kapanır, ülke tutulmaya devam eder.</summary>
    [HttpPost("{id:guid}/suspend")]
    public async Task<IActionResult> Suspend(Guid id)
    {
        if (await AdminOnly() is { } e) return e;
        var org = await FlagOrg(id);
        if (org is null) return NotFound();
        if (!org.IsApproved) return Conflict(new { message = "Only confirmed accounts can be suspended." });
        org.IsApproved = false;
        await db.SaveChangesAsync();
        foreach (var u in await db.Users.Where(x => x.OrganizationId == id).ToListAsync())
        {
            await userManager.AddClaimAsync(u, new System.Security.Claims.Claim(ConfigController.SuspendedClaim, DateTime.UtcNow.ToString("o")));
            await userManager.UpdateSecurityStampAsync(u);   // açık oturumlar geçersiz olur
        }
        await Notify(id, new("[MRV-TR] Flag state account suspended", "[MRV-TR] Bayrak Devleti hesabı askıya alındı"),
            new("<p>Your Flag State account in MRV-TR has been suspended by the System Administrator. You can no longer log in.</p>",
                "<p>MRV-TR'deki Bayrak Devleti hesabınız Sistem Yöneticisi tarafından askıya alındı. Artık giriş yapamazsınız.</p>"));
        return Ok(new { suspended = true });
    }

    /// <summary>H46: askıdaki hesabı yeniden etkinleştir.</summary>
    [HttpPost("{id:guid}/reactivate")]
    public async Task<IActionResult> Reactivate(Guid id)
    {
        if (await AdminOnly() is { } e) return e;
        var org = await FlagOrg(id);
        if (org is null) return NotFound();
        var ids = await db.Users.Where(x => x.OrganizationId == id).Select(x => x.Id).ToListAsync();
        var claims = await db.UserClaims.Where(c => ids.Contains(c.UserId) && c.ClaimType == ConfigController.SuspendedClaim).ToListAsync();
        if (org.IsApproved || claims.Count == 0) return Conflict(new { message = "Only suspended accounts can be reactivated." });
        db.UserClaims.RemoveRange(claims);
        org.IsApproved = true;
        await db.SaveChangesAsync();
        await Notify(id, new("[MRV-TR] Flag state account reactivated", "[MRV-TR] Bayrak Devleti hesabı yeniden etkinleştirildi"),
            new("<p>Your Flag State account in MRV-TR has been reactivated by the System Administrator. You can now log in again.</p>",
                "<p>MRV-TR'deki Bayrak Devleti hesabınız Sistem Yöneticisi tarafından yeniden etkinleştirildi. Tekrar giriş yapabilirsiniz.</p>"));
        return Ok(new { reactivated = true });
    }
}
