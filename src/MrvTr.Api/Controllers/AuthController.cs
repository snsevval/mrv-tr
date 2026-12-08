using MrvTr.Infrastructure.Email;
using Microsoft.AspNetCore.RateLimiting;
using MrvTr.Api.Hosting;
using MrvTr.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Controllers;

public record LoginRequest(string Username, string Password);

/// <summary>
/// Kimlik: giriş (çerez), çıkış, "ben kimim" (mevcut kullanıcı + kurum + çalışma alanı + rol).
/// Çalışma alanı = bağlı olunan kurumun türü (rapor Tablo 41).
/// </summary>
[ApiController]
[Route("api/auth")]
public class AuthController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    MrvTrDbContext db) : ControllerBase
{
    public record ChangePasswordRequest(string? CurrentPassword, string? NewPassword, string? RetypePassword);

    // İlk girişte zorunlu parola değişikliği (created user) — başarıyla değişince işaret kalkar, oturum yenilenir
    [EnableRateLimiting(Security.LoginPolicy)]
    [HttpPost("change-password")]
    [Microsoft.AspNetCore.Authorization.Authorize]
    [ProducesResponseType<CurrentUser>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest req)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();
        if (string.IsNullOrEmpty(req.CurrentPassword) || string.IsNullOrEmpty(req.NewPassword))
            return UnprocessableEntity(new { message = "Please fill in the mandatory fields." });
        if (req.NewPassword != req.RetypePassword)
            return UnprocessableEntity(new { message = "The passwords do not match." });
        if (req.NewPassword == req.CurrentPassword)
            return UnprocessableEntity(new { message = "The new password must be different from the current password." });
        var result = await userManager.ChangePasswordAsync(user, req.CurrentPassword, req.NewPassword);
        if (!result.Succeeded)
            return UnprocessableEntity(new { message = result.Errors.Any(e => e.Code == "PasswordMismatch")
                ? "The current password is not correct." : string.Join(" ", result.Errors.Select(e => e.Description)) });
        var must = (await userManager.GetClaimsAsync(user)).Where(c => c.Type == MrvTr.Application.Configuration.ConfigService.MustChangePasswordClaim).ToList();
        if (must.Count > 0) await userManager.RemoveClaimsAsync(user, must);
        await signInManager.RefreshSignInAsync(user);
        return Ok(await BuildMe(user));
    }

    [EnableRateLimiting(Security.LoginPolicy)]
    [HttpPost("login")]
    [ProducesResponseType<CurrentUser>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var user = await userManager.FindByNameAsync(request.Username)
                   ?? await userManager.FindByEmailAsync(request.Username);
        if (user is null)
            { MrvTr.Infrastructure.Telemetry.LoginFailures.Add(1); return Unauthorized(new { message = "Invalid username or password." }); }

        // Config > Users: son kullanma tarihi geçmiş kullanıcı giriş yapamaz
        var claims = await userManager.GetClaimsAsync(user);
        var expiry = claims.FirstOrDefault(c => c.Type == MrvTr.Application.Configuration.ConfigService.ExpiryClaim)?.Value;
        if (expiry is not null && string.CompareOrdinal(expiry, TurkeyTime.Today.ToString("yyyy-MM-dd")) < 0)
            return Unauthorized(new { message = "Your user account has expired." });

        // E2: kurum yöneticisinin pasifleştirdiği kullanıcı giriş yapamaz
        if (claims.Any(c => c.Type == MrvTr.Application.Configuration.ConfigService.DeactivatedClaim)
            && await userManager.CheckPasswordAsync(user, request.Password))
            return StatusCode(403, new { message = "Your user account has been deactivated by the administrator of your organisation. Please contact your administrator." });

        var result = await signInManager.PasswordSignInAsync(user, request.Password, isPersistent: true, lockoutOnFailure: true);
        if (result.IsLockedOut)
            return StatusCode(403, new { message = "Your account is temporarily locked after several failed login attempts. Please try again later or contact the System Administrator." });
        if (!result.Succeeded)
            { MrvTr.Infrastructure.Telemetry.LoginFailures.Add(1); return Unauthorized(new { message = "Invalid username or password." }); }

        // THETIS: Flag State hesabı, sistem yöneticisi yasal yetkiyi onaylayana kadar kullanılamaz
        var account = await db.Organizations.FindAsync(user.OrganizationId);
        if (account is { Type: MrvTr.Domain.OrganizationType.YetkiliIdare, IsApproved: false })
        {
            await signInManager.SignOutAsync();
            if (claims.Any(c => c.Type == MrvTr.Application.Configuration.ConfigService.SuspendedClaim))
                return StatusCode(403, new { message = "Your Flag State account has been suspended by the System Administrator." });
            return StatusCode(403, new { message = "Your Flag State account has not yet been confirmed by the System Administrator. You will be informed by email once your legal mandate is confirmed." });
        }

        // H50: sistem yöneticisinin askıya aldığı hesap giriş yapamaz
        if (claims.Any(c => c.Type == MrvTr.Application.Configuration.ConfigService.SuspendedClaim))
        {
            await signInManager.SignOutAsync();
            return StatusCode(403, new { message = "Your account has been suspended by the System Administrator. Please contact the support team." });
        }

        // Last Login (Config > Users listesi için)
        var now = new System.Security.Claims.Claim(MrvTr.Application.Configuration.ConfigService.LastLoginClaim, DateTime.UtcNow.ToString("o"));
        var last = claims.FirstOrDefault(c => c.Type == MrvTr.Application.Configuration.ConfigService.LastLoginClaim);
        if (last is null) await userManager.AddClaimAsync(user, now);
        else await userManager.ReplaceClaimAsync(user, last, now);

        await RememberLangAsync(user);
        return Ok(await BuildMe(user));
    }

    /// <summary>E-postalar kullanıcının arayüz dilinde gider: istek başlığındaki dil (X-Mrv-Lang) kullanıcıya kaydedilir.</summary>
    private async Task RememberLangAsync(ApplicationUser user)
    {
        var h = Request.Headers["X-Mrv-Lang"].ToString().ToLowerInvariant();
        if (h is not ("tr" or "en")) return;
        var cur = await db.UserClaims.FirstOrDefaultAsync(c => c.UserId == user.Id && c.ClaimType == MrvTr.Infrastructure.Email.EmailSender.LangClaim);
        if (cur?.ClaimValue == h) return;
        if (cur is null) db.UserClaims.Add(new Microsoft.AspNetCore.Identity.IdentityUserClaim<string> { UserId = user.Id, ClaimType = MrvTr.Infrastructure.Email.EmailSender.LangClaim, ClaimValue = h });
        else cur.ClaimValue = h;
        await db.SaveChangesAsync();
    }

    /// <summary>Oturumun bitiş zamanı (oturumu uzatmaz): arayüz bitmeden önce uyarır.</summary>
    [Microsoft.AspNetCore.Authorization.Authorize]
    [HttpGet("session")]
    public async Task<IActionResult> Session()
    {
        var auth = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        if (!auth.Succeeded || auth.Properties?.ExpiresUtc is not { } expires) return Unauthorized();
        return Ok(SessionInfo(expires));
    }

    /// <summary>"Devam et": oturum yeniden başlatılır (bitiş zamanı şimdi + oturum süresi).</summary>
    [Microsoft.AspNetCore.Authorization.Authorize]
    [HttpPost("session/refresh")]
    public async Task<IActionResult> RefreshSession()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();
        if (await db.UserClaims.AnyAsync(c => c.UserId == user.Id && (c.ClaimType == MrvTr.Application.Configuration.ConfigService.SuspendedClaim || c.ClaimType == MrvTr.Application.Configuration.ConfigService.DeactivatedClaim)))
            return Unauthorized();
        await signInManager.SignInAsync(user, isPersistent: true);
        return Ok(SessionInfo(DateTimeOffset.UtcNow.Add(SessionLength)));
    }

    private TimeSpan SessionLength => HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions>>()
        .Get(IdentityConstants.ApplicationScheme).ExpireTimeSpan;

    // uyarı son 5 dakikada (kısa oturumda sürenin yarısında)
    private object SessionInfo(DateTimeOffset expires) => new
    {
        expiresAt = expires, now = DateTimeOffset.UtcNow,
        warnSeconds = (int)Math.Min(300, SessionLength.TotalSeconds / 2),
    };

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<ActionResult<CurrentUser>> Me()
    {
        if (User.Identity?.IsAuthenticated != true)
            return Unauthorized();

        var user = await userManager.GetUserAsync(User);
        if (user is null)
            return Unauthorized();
        // H50: oturum açıkken askıya alınan kullanıcı bir sonraki ekran geçişinde çıkarılır
        if (await db.UserClaims.AnyAsync(c => c.UserId == user.Id && (c.ClaimType == MrvTr.Application.Configuration.ConfigService.SuspendedClaim || c.ClaimType == MrvTr.Application.Configuration.ConfigService.DeactivatedClaim)))
        {
            await signInManager.SignOutAsync();
            return Unauthorized();
        }
        await RememberLangAsync(user);

        return Ok(await BuildMe(user));
    }

    private async Task<CurrentUser> BuildMe(ApplicationUser user)
    {
        var org = await db.Organizations.FindAsync(user.OrganizationId);
        // kullanıcının kendi şehir / ülkesi (Config özeti) — profil claim'leri
        var profile = await db.UserClaims.Where(c => c.UserId == user.Id
                && (c.ClaimType == MrvTr.Application.Configuration.ConfigService.ClaimPrefix + "city" || c.ClaimType == MrvTr.Application.Configuration.ConfigService.ClaimPrefix + "country"))
            .Select(c => new { c.ClaimType, c.ClaimValue }).ToListAsync();
        string? P(string k) => profile.FirstOrDefault(c => c.ClaimType == MrvTr.Application.Configuration.ConfigService.ClaimPrefix + k)?.ClaimValue;
        var isVerifier = org is not null && org.Type == MrvTr.Domain.OrganizationType.Dogrulayici;
        var verifierCompanies = isVerifier
            ? await MrvTr.Application.Configuration.ConfigService.VerifierCompanies(db, org!.Id)
                .Select(o => db.VerifierAccreditations.Any(a => a.VerifierId == o.Id))
                .ToListAsync()
            : new List<bool>();
        var flags = await db.UserClaims.Where(c => c.UserId == user.Id
                && (c.ClaimType == MrvTr.Application.Configuration.ConfigService.MustChangePasswordClaim || c.ClaimType == MrvTr.Application.Configuration.ConfigService.ClaimPrefix + "createdBy"))
            .Select(c => c.ClaimType).ToListAsync();
        return new CurrentUser(
            // Config > Users > Add User: "Request new password at next login"
            MustChangePassword: flags.Contains(MrvTr.Application.Configuration.ConfigService.MustChangePasswordClaim),
            // "created user": ortaklık kuramaz, diğer kullanıcıları yönetemez
            CreatedUser: flags.Contains(MrvTr.Application.Configuration.ConfigService.ClaimPrefix + "createdBy"),
            City: P("city"), Country: P("country"),
            UserId: user.Id, UserName: user.UserName, FullName: user.FullName, Email: user.Email,
            OrganizationId: user.OrganizationId, OrganizationName: org?.Name,
            Workspace: org?.Type,   // Sirket / Dogrulayici / YetkiliIdare / SistemYonetimi
            // Bayrak devleti = ülkesi belli Yetkili İdare KURUMU (kullanıcının profil ülkesi değil; H35)
            FlagState: org is { Type: MrvTr.Domain.OrganizationType.YetkiliIdare } && !string.IsNullOrWhiteSpace(org.Country),
            OrgRole: user.Role,
            // THETIS mesaj panosu: hiç doğrulayıcı kurumu tanımlanmadı → Warning; tanımlı kurumda akreditasyon yok → Info
            DetailsPending: isVerifier && verifierCompanies.Count == 0,
            AccreditationPending: isVerifier && verifierCompanies.Any(accredited => !accredited));
    }
}

/// <summary>
/// Oturumdaki kullanıcı (giriş, parola değişikliği ve /api/auth/me yanıtı). <c>Workspace</c>: kurum türü (hangi çalışma alanı);
/// <c>OrgRole</c>: kurum içi rol; <c>FlagState</c>: ülkesi belli yetkili idare (bayrak devleti).
/// </summary>
public sealed record CurrentUser(
    bool MustChangePassword, bool CreatedUser, string? City, string? Country, string UserId, string? UserName, string? FullName,
    string? Email, Guid OrganizationId, string? OrganizationName, OrganizationType? Workspace, bool FlagState, OrgRole OrgRole,
    bool DetailsPending, bool AccreditationPending);
