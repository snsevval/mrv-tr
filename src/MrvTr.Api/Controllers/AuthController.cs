using Microsoft.EntityFrameworkCore;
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
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var user = await userManager.FindByNameAsync(request.Username)
                   ?? await userManager.FindByEmailAsync(request.Username);
        if (user is null)
            return Unauthorized(new { message = "Kullanıcı adı veya parola hatalı." });

        // Config > Users: son kullanma tarihi geçmiş kullanıcı giriş yapamaz
        var claims = await userManager.GetClaimsAsync(user);
        var expiry = claims.FirstOrDefault(c => c.Type == ConfigController.ExpiryClaim)?.Value;
        if (expiry is not null && string.CompareOrdinal(expiry, DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd")) < 0)
            return Unauthorized(new { message = "Kullanıcı hesabının süresi dolmuş." });

        var result = await signInManager.PasswordSignInAsync(user, request.Password, isPersistent: true, lockoutOnFailure: true);
        if (!result.Succeeded)
            return Unauthorized(new { message = "Kullanıcı adı veya parola hatalı." });

        // Last Login (Config > Users listesi için)
        var now = new System.Security.Claims.Claim(ConfigController.LastLoginClaim, DateTime.UtcNow.ToString("o"));
        var last = claims.FirstOrDefault(c => c.Type == ConfigController.LastLoginClaim);
        if (last is null) await userManager.AddClaimAsync(user, now);
        else await userManager.ReplaceClaimAsync(user, last, now);

        return Ok(await BuildMe(user));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        if (User.Identity?.IsAuthenticated != true)
            return Unauthorized();

        var user = await userManager.GetUserAsync(User);
        if (user is null)
            return Unauthorized();

        return Ok(await BuildMe(user));
    }

    private async Task<object> BuildMe(ApplicationUser user)
    {
        var org = await db.Organizations.FindAsync(user.OrganizationId);
        // kullanıcının kendi şehir / ülkesi (Config özeti) — profil claim'leri
        var profile = await db.UserClaims.Where(c => c.UserId == user.Id
                && (c.ClaimType == ConfigController.ClaimPrefix + "city" || c.ClaimType == ConfigController.ClaimPrefix + "country"))
            .Select(c => new { c.ClaimType, c.ClaimValue }).ToListAsync();
        string? P(string k) => profile.FirstOrDefault(c => c.ClaimType == ConfigController.ClaimPrefix + k)?.ClaimValue;
        var isVerifier = org is not null && org.Type == MrvTr.Domain.OrganizationType.Dogrulayici;
        var verifierCompanies = isVerifier
            ? await ConfigController.VerifierCompanies(db, org!.Id)
                .Select(o => o.Nab != null && o.Nab != "" && o.AccreditationNumber != null && o.AccreditationNumber != "")
                .ToListAsync()
            : new List<bool>();
        return new
        {
            city = P("city"),
            country = P("country"),
            userId = user.Id,
            userName = user.UserName,
            fullName = user.FullName,
            email = user.Email,
            organizationId = user.OrganizationId,
            organizationName = org?.Name,
            workspace = org?.Type.ToString(),   // Sirket / Dogrulayici / YetkiliIdare / SistemYonetimi
            orgRole = user.Role.ToString(),
            // THETIS mesaj panosu: doğrulayıcı kurum künyesi (principal place of business / NAB / akreditasyon) girilmemiş
            // THETIS mesaj panosu: hiç doğrulayıcı kurumu tanımlanmadı → Warning; tanımlı kurumda akreditasyon yok → Info
            detailsPending = isVerifier && verifierCompanies.Count == 0,
            accreditationPending = isVerifier && verifierCompanies.Any(accredited => !accredited),
        };
    }
}
