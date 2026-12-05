using Microsoft.Extensions.Configuration;
using MrvTr.Application.Common;
using MrvTr.Application.Messaging;
using MrvTr.Infrastructure.Email;
using MrvTr.Infrastructure.Email;
using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Administration;

/// <summary>
/// H50: sistem yöneticisinin hesap yönetimi. Bütün kullanıcıları listeler; hesabı askıya alır / yeniden etkinleştirir,
/// kilidi açar, parola sıfırlama e-postası gönderir. Her işlem gerekçesiyle değiştirilemez kayda (AccountEvents) yazılır.
/// Sistem yönetimi iş verisine (rapor, plan) dokunmaz; bayrak devleti hesaplarının yasal yetkisi Flag States ekranındadır.
/// </summary>
public sealed class AdminUserService(UserManager<ApplicationUser> userManager, MrvTrDbContext db, IConfiguration config,
    MrvTr.Infrastructure.Email.EmailSender mail)
{
    private static Result<object> Ok(object value) => Result<object>.Success(value);
    private static Result<object> Ok() => Result<object>.Success(Nothing.Value);
    private static Result<object> CreatedAt(string location, object body) => Result<object>.Success(new Common.CreatedAt(location, body));

    public record ReasonRequest(string? Reason);

    private async Task<(ApplicationUser? me, Error? error)> AdminAsync(Actor actor)
    {
        var me = actor.User;
        if (me is null) return (null, Error.Forbidden());
        var org = await db.Organizations.FindAsync(me.OrganizationId);
        return org?.Type == OrganizationType.SistemYonetimi ? (me, null) : (me, Error.Forbidden());
    }

    private static string TypeText(OrganizationType t, string? country) => t switch
    {
        OrganizationType.Sirket => "Company",
        OrganizationType.Dogrulayici => "Verifier",
        OrganizationType.YetkiliIdare => string.IsNullOrWhiteSpace(country) ? "Administering Authority" : "Flag State",
        OrganizationType.SistemYonetimi => "System Administration",
        _ => t.ToString(),
    };
    public async Task<Result<object>> List(Actor actor)
    {
        var (_, error) = await AdminAsync(actor);
        if (error is not null) return error;
        var users = await db.Users.AsNoTracking().ToListAsync();
        var orgs = await db.Organizations.AsNoTracking().ToDictionaryAsync(o => o.Id);
        var claims = (await db.UserClaims.AsNoTracking().Where(c => c.ClaimType != null && c.ClaimType.StartsWith(MrvTr.Application.Configuration.ConfigService.ClaimPrefix)).ToListAsync())
            .GroupBy(c => c.UserId).ToDictionary(g => g.Key, g => g.ToList());
        string? Claim(string id, string type) => claims.TryGetValue(id, out var l) ? l.FirstOrDefault(c => c.ClaimType == type)?.ClaimValue : null;
        var today = TurkeyTime.Today.ToString("yyyy-MM-dd");
        var now = DateTimeOffset.UtcNow;
        return Ok(new
        {
            users = users.OrderBy(u => u.UserName).Select(u =>
            {
                orgs.TryGetValue(u.OrganizationId, out var org);
                var expiry = Claim(u.Id, MrvTr.Application.Configuration.ConfigService.ExpiryClaim);
                var flagPending = org is { Type: OrganizationType.YetkiliIdare, IsApproved: false } && !string.IsNullOrWhiteSpace(org.Country);
                var status = Claim(u.Id, MrvTr.Application.Configuration.ConfigService.SuspendedClaim) is not null && !flagPending ? "Suspended"
                    : flagPending ? "Flag State not confirmed"
                    : u.LockoutEnd is { } le && le > now ? "Locked"
                    : expiry is not null && string.CompareOrdinal(expiry, today) < 0 ? "Expired" : "Active";
                return new
                {
                    u.Id, userName = u.UserName, name = u.FullName, email = u.Email,
                    organization = org?.Name, organizationType = org is null ? "" : TypeText(org.Type, org.Country),
                    role = u.Role.ToString(), created = Claim(u.Id, MrvTr.Application.Configuration.ConfigService.ClaimPrefix + "createdBy") is not null,
                    lastLogin = Claim(u.Id, MrvTr.Application.Configuration.ConfigService.LastLoginClaim), expiryDate = expiry, status,
                    isMe = u.Id == actor.UserId,
                    // bayrak devletinin yasal yetkisi Flag States ekranından yönetilir
                    managedInFlagStates = flagPending,
                };
            }),
        });
    }
    public async Task<Result<object>> History(Actor actor, string id)
    {
        var (_, error) = await AdminAsync(actor);
        if (error is not null) return error;
        return Ok(new { events = await db.AccountEvents.AsNoTracking().Where(e => e.UserId == id).OrderByDescending(e => e.At)
            .Select(e => new { e.At, e.Action, e.ByUserName, e.Reason }).ToListAsync() });
    }

    private async Task<(ApplicationUser? me, ApplicationUser? user, Error? error)> TargetAsync(Actor actor, string id)
    {
        var (me, error) = await AdminAsync(actor);
        if (error is not null) return (null, null, error);
        var user = await userManager.FindByIdAsync(id);
        if (user is null) return (me, null, Error.NotFound());
        return (me, user, null);
    }

    private void Log(string userId, string action, ApplicationUser me, string? reason) =>
        db.AccountEvents.Add(new AccountEvent { UserId = userId, Action = action, ByUserName = me.FullName ?? me.UserName ?? "", Reason = reason });

    /// <param name="now">Kullanıcının o an beklediği e-posta (parola sıfırlama): kuyruğa girmeden hemen gönderilir.</param>
    private async Task Tell(ApplicationUser u, MrvTr.Infrastructure.Email.EmailSender.L subject, MrvTr.Infrastructure.Email.EmailSender.L body, bool now = false)
    {
        if (string.IsNullOrEmpty(u.Email)) return;
        var fullBody = MrvTr.Infrastructure.Email.EmailSender.Dear(u.FullName ?? u.UserName) + body
            + MrvTr.Infrastructure.Email.EmailSender.SupportLine + MrvTr.Infrastructure.Email.EmailSender.NoReply;
        if (now) await mail.SendNowAsync(u.Email, "[MRV-TR] " + subject, fullBody);
        else await mail.SendAsync(u.Email, "[MRV-TR] " + subject, fullBody);
    }
    public async Task<Result<object>> Suspend(Actor actor, string id, ReasonRequest req)
    {
        var (me, user, error) = await TargetAsync(actor, id);
        if (error is not null) return error;
        var reason = (req.Reason ?? "").Trim();
        if (reason.Length == 0) return Error.Invalid("Please enter the reason for suspending the account.");
        if (reason.Length > 1000) return Error.Invalid("The reason is too long (max 1000 characters).");
        if (user!.Id == me!.Id) return Error.Conflict("You cannot suspend your own account.");
        var claims = await userManager.GetClaimsAsync(user);
        if (claims.Any(c => c.Type == MrvTr.Application.Configuration.ConfigService.SuspendedClaim)) return Error.Conflict("The account is already suspended.");
        await userManager.AddClaimAsync(user, new System.Security.Claims.Claim(MrvTr.Application.Configuration.ConfigService.SuspendedClaim, DateTime.UtcNow.ToString("o")));
        // açık oturumlar da düşer (çerez, güvenlik damgası doğrulamasında geçersiz olur)
        await userManager.UpdateSecurityStampAsync(user);
        Log(user.Id, "Suspended", me, reason);
        await db.SaveChangesAsync();
        await Tell(user, new("Your account has been suspended", "Hesabınız askıya alındı"),
            new($"<p>The System Administrator has suspended your MRV-TR account.</p><p><b>Reason:</b> {WebUtility.HtmlEncode(reason)}</p>",
                $"<p>Sistem Yöneticisi MRV-TR hesabınızı askıya aldı.</p><p><b>Gerekçe:</b> {WebUtility.HtmlEncode(reason)}</p>"));
        return Ok(new { status = "Suspended" });
    }
    public async Task<Result<object>> Reactivate(Actor actor, string id, ReasonRequest req)
    {
        var (me, user, error) = await TargetAsync(actor, id);
        if (error is not null) return error;
        var org = await db.Organizations.FindAsync(user!.OrganizationId);
        if (org is { Type: OrganizationType.YetkiliIdare, IsApproved: false } && !string.IsNullOrWhiteSpace(org.Country))
            return Error.Conflict("This Flag State account is managed in Flag States (confirm or reactivate the legal mandate there).");
        var suspended = (await userManager.GetClaimsAsync(user)).Where(c => c.Type == MrvTr.Application.Configuration.ConfigService.SuspendedClaim).ToList();
        if (suspended.Count == 0) return Error.Conflict("The account is not suspended.");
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
    public async Task<Result<object>> Unlock(Actor actor, string id)
    {
        var (me, user, error) = await TargetAsync(actor, id);
        if (error is not null) return error;
        if (user!.LockoutEnd is not { } end || end <= DateTimeOffset.UtcNow) return Error.Conflict("The account is not locked.");
        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);
        Log(user.Id, "Unlocked", me!, null);
        await db.SaveChangesAsync();
        return Ok(new { status = "Active" });
    }
    public async Task<Result<object>> SendPasswordReset(Actor actor, string id, string publicBaseUrl)
    {
        var (me, user, error) = await TargetAsync(actor, id);
        if (error is not null) return error;
        if (string.IsNullOrEmpty(user!.Email)) return Error.Invalid("The user has no email address.");
        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var link = publicBaseUrl + $"/#public/reset-password/{Uri.EscapeDataString(user.Id)}/{Uri.EscapeDataString(token)}";
        var url = WebUtility.HtmlEncode(link);
        await Tell(user, now: true, subject: new("Password reset for MRV-TR", "MRV-TR parola sıfırlama"), body:
            new("<p>The System Administrator has started a password reset for your MRV-TR account.</p>"
                + $"<p>To define a new password, please click <a href=\"{url}\">here</a>.</p>"
                + $"<p>If the link does not work, copy this address into your browser:<br>{url}</p>",
                "<p>Sistem Yöneticisi MRV-TR hesabınız için parola sıfırlama başlattı.</p>"
                + $"<p>Yeni parola belirlemek için <a href=\"{url}\">buraya</a> tıklayın.</p>"
                + $"<p>Bağlantı çalışmazsa bu adresi tarayıcınıza kopyalayın:<br>{url}</p>"));
        if (mail.LastSendFailed) return Error.Unavailable("The password reset email could not be sent.");
        Log(user.Id, "PasswordResetSent", me!, null);
        await db.SaveChangesAsync();
        return Ok(new { message = $"A password reset email has been sent to {user.Email}." });
    }
}
