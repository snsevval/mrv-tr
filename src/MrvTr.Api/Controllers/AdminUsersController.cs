using MrvTr.Infrastructure.Email;
using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Controllers;

/// <summary>
/// H50: sistem yöneticisinin hesap yönetimi. Bütün kullanıcıları listeler; hesabı askıya alır / yeniden etkinleştirir,
/// kilidi açar, parola sıfırlama e-postası gönderir. Her işlem gerekçesiyle değiştirilemez kayda (AccountEvents) yazılır.
/// Sistem yönetimi iş verisine (rapor, plan) dokunmaz; bayrak devleti hesaplarının yasal yetkisi Flag States ekranındadır.
/// </summary>
[ApiController]
[Authorize]
[Route("api/admin/users")]
public class AdminUsersController(UserManager<ApplicationUser> userManager, MrvTrDbContext db, IConfiguration config,
    MrvTr.Infrastructure.Email.EmailSender mail) : ControllerBase
{
    public record ReasonRequest(string? Reason);

    private async Task<(ApplicationUser? me, IActionResult? error)> AdminAsync()
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return (null, Unauthorized());
        var org = await db.Organizations.FindAsync(me.OrganizationId);
        return org?.Type == OrganizationType.SistemYonetimi ? (me, null) : (me, Forbid());
    }

    private static string TypeText(OrganizationType t, string? country) => t switch
    {
        OrganizationType.Sirket => "Company",
        OrganizationType.Dogrulayici => "Verifier",
        OrganizationType.YetkiliIdare => string.IsNullOrWhiteSpace(country) ? "Administering Authority" : "Flag State",
        OrganizationType.SistemYonetimi => "System Administration",
        _ => t.ToString(),
    };

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var (_, error) = await AdminAsync();
        if (error is not null) return error;
        var users = await db.Users.AsNoTracking().ToListAsync();
        var orgs = await db.Organizations.AsNoTracking().ToDictionaryAsync(o => o.Id);
        var claims = (await db.UserClaims.AsNoTracking().Where(c => c.ClaimType != null && c.ClaimType.StartsWith(ConfigController.ClaimPrefix)).ToListAsync())
            .GroupBy(c => c.UserId).ToDictionary(g => g.Key, g => g.ToList());
        string? Claim(string id, string type) => claims.TryGetValue(id, out var l) ? l.FirstOrDefault(c => c.ClaimType == type)?.ClaimValue : null;
        var today = TurkeyTime.Today.ToString("yyyy-MM-dd");
        var now = DateTimeOffset.UtcNow;
        return Ok(new
        {
            users = users.OrderBy(u => u.UserName).Select(u =>
            {
                orgs.TryGetValue(u.OrganizationId, out var org);
                var expiry = Claim(u.Id, ConfigController.ExpiryClaim);
                var flagPending = org is { Type: OrganizationType.YetkiliIdare, IsApproved: false } && !string.IsNullOrWhiteSpace(org.Country);
                var status = Claim(u.Id, ConfigController.SuspendedClaim) is not null && !flagPending ? "Suspended"
                    : flagPending ? "Flag State not confirmed"
                    : u.LockoutEnd is { } le && le > now ? "Locked"
                    : expiry is not null && string.CompareOrdinal(expiry, today) < 0 ? "Expired" : "Active";
                return new
                {
                    u.Id, userName = u.UserName, name = u.FullName, email = u.Email,
                    organization = org?.Name, organizationType = org is null ? "" : TypeText(org.Type, org.Country),
                    role = u.Role.ToString(), created = Claim(u.Id, ConfigController.ClaimPrefix + "createdBy") is not null,
                    lastLogin = Claim(u.Id, ConfigController.LastLoginClaim), expiryDate = expiry, status,
                    isMe = u.Id == userManager.GetUserId(User),
                    // bayrak devletinin yasal yetkisi Flag States ekranından yönetilir
                    managedInFlagStates = flagPending,
                };
            }),
        });
    }

    [HttpGet("{id}/history")]
    public async Task<IActionResult> History(string id)
    {
        var (_, error) = await AdminAsync();
        if (error is not null) return error;
        return Ok(new { events = await db.AccountEvents.AsNoTracking().Where(e => e.UserId == id).OrderByDescending(e => e.At)
            .Select(e => new { e.At, e.Action, e.ByUserName, e.Reason }).ToListAsync() });
    }

    private async Task<(ApplicationUser? me, ApplicationUser? user, IActionResult? error)> TargetAsync(string id)
    {
        var (me, error) = await AdminAsync();
        if (error is not null) return (null, null, error);
        var user = await userManager.FindByIdAsync(id);
        if (user is null) return (me, null, NotFound());
        return (me, user, null);
    }

    private void Log(string userId, string action, ApplicationUser me, string? reason) =>
        db.AccountEvents.Add(new AccountEvent { UserId = userId, Action = action, ByUserName = me.FullName ?? me.UserName ?? "", Reason = reason });

    private async Task Tell(ApplicationUser u, MrvTr.Infrastructure.Email.EmailSender.L subject, MrvTr.Infrastructure.Email.EmailSender.L body)
    {
        if (string.IsNullOrEmpty(u.Email)) return;
        await mail.SendAsync(u.Email, "[MRV-TR] " + subject, MrvTr.Infrastructure.Email.EmailSender.Dear(u.FullName ?? u.UserName) + body
            + MrvTr.Infrastructure.Email.EmailSender.SupportLine + MrvTr.Infrastructure.Email.EmailSender.NoReply);
    }

    [HttpPost("{id}/suspend")]
    public async Task<IActionResult> Suspend(string id, ReasonRequest req)
    {
        var (me, user, error) = await TargetAsync(id);
        if (error is not null) return error;
        var reason = (req.Reason ?? "").Trim();
        if (reason.Length == 0) return UnprocessableEntity(new { message = "Please enter the reason for suspending the account." });
        if (reason.Length > 1000) return UnprocessableEntity(new { message = "The reason is too long (max 1000 characters)." });
        if (user!.Id == me!.Id) return Conflict(new { message = "You cannot suspend your own account." });
        var claims = await userManager.GetClaimsAsync(user);
        if (claims.Any(c => c.Type == ConfigController.SuspendedClaim)) return Conflict(new { message = "The account is already suspended." });
        await userManager.AddClaimAsync(user, new System.Security.Claims.Claim(ConfigController.SuspendedClaim, DateTime.UtcNow.ToString("o")));
        // açık oturumlar da düşer (çerez, güvenlik damgası doğrulamasında geçersiz olur)
        await userManager.UpdateSecurityStampAsync(user);
        Log(user.Id, "Suspended", me, reason);
        await db.SaveChangesAsync();
        await Tell(user, new("Your account has been suspended", "Hesabınız askıya alındı"),
            new($"<p>The System Administrator has suspended your MRV-TR account.</p><p><b>Reason:</b> {WebUtility.HtmlEncode(reason)}</p>",
                $"<p>Sistem Yöneticisi MRV-TR hesabınızı askıya aldı.</p><p><b>Gerekçe:</b> {WebUtility.HtmlEncode(reason)}</p>"));
        return Ok(new { status = "Suspended" });
    }

    [HttpPost("{id}/reactivate")]
    public async Task<IActionResult> Reactivate(string id, ReasonRequest req)
    {
        var (me, user, error) = await TargetAsync(id);
        if (error is not null) return error;
        var org = await db.Organizations.FindAsync(user!.OrganizationId);
        if (org is { Type: OrganizationType.YetkiliIdare, IsApproved: false } && !string.IsNullOrWhiteSpace(org.Country))
            return Conflict(new { message = "This Flag State account is managed in Flag States (confirm or reactivate the legal mandate there)." });
        var suspended = (await userManager.GetClaimsAsync(user)).Where(c => c.Type == ConfigController.SuspendedClaim).ToList();
        if (suspended.Count == 0) return Conflict(new { message = "The account is not suspended." });
        await userManager.RemoveClaimsAsync(user, suspended);
        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);
        Log(user.Id, "Reactivated", me!, (req.Reason ?? "").Trim() is { Length: > 0 } r ? r : null);
        await db.SaveChangesAsync();
        await Tell(user, new("Your account has been reactivated", "Hesabınız yeniden etkinleştirildi"),
            new("<p>The System Administrator has reactivated your MRV-TR account. You can log in again.</p>",
                "<p>Sistem Yöneticisi MRV-TR hesabınızı yeniden etkinleştirdi. Tekrar giriş yapabilirsiniz.</p>"));
        return Ok(new { status = "Active" });
    }

    [HttpPost("{id}/unlock")]
    public async Task<IActionResult> Unlock(string id)
    {
        var (me, user, error) = await TargetAsync(id);
        if (error is not null) return error;
        if (user!.LockoutEnd is not { } end || end <= DateTimeOffset.UtcNow) return Conflict(new { message = "The account is not locked." });
        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);
        Log(user.Id, "Unlocked", me!, null);
        await db.SaveChangesAsync();
        return Ok(new { status = "Active" });
    }

    [HttpPost("{id}/send-password-reset")]
    public async Task<IActionResult> SendPasswordReset(string id)
    {
        var (me, user, error) = await TargetAsync(id);
        if (error is not null) return error;
        if (string.IsNullOrEmpty(user!.Email)) return UnprocessableEntity(new { message = "The user has no email address." });
        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var link = MrvTr.Api.Services.PublicUrl.Resolve(Request, config) + $"/#public/reset-password/{Uri.EscapeDataString(user.Id)}/{Uri.EscapeDataString(token)}";
        var url = WebUtility.HtmlEncode(link);
        await Tell(user, new("Password reset for MRV-TR", "MRV-TR parola sıfırlama"),
            new("<p>The System Administrator has started a password reset for your MRV-TR account.</p>"
                + $"<p>To define a new password, please click <a href=\"{url}\">here</a>.</p>"
                + $"<p>If the link does not work, copy this address into your browser:<br>{url}</p>",
                "<p>Sistem Yöneticisi MRV-TR hesabınız için parola sıfırlama başlattı.</p>"
                + $"<p>Yeni parola belirlemek için <a href=\"{url}\">buraya</a> tıklayın.</p>"
                + $"<p>Bağlantı çalışmazsa bu adresi tarayıcınıza kopyalayın:<br>{url}</p>"));
        if (mail.LastSendFailed) return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "The password reset email could not be sent." });
        Log(user.Id, "PasswordResetSent", me!, null);
        await db.SaveChangesAsync();
        return Ok(new { message = $"A password reset email has been sent to {user.Email}." });
    }
}
