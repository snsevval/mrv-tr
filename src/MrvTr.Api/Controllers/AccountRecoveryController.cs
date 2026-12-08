using MrvTr.Infrastructure.Email;
using Microsoft.AspNetCore.RateLimiting;
using MrvTr.Api.Hosting;
using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Infrastructure.Identity;

namespace MrvTr.Api.Controllers;

/// <summary>
/// THETIS giriş sayfası: "I have forgotten my password" / "I have forgotten my username".
/// Parola: kullanıcı adı veya e-posta → sıfırlama bağlantısı e-postayla (24 saat); bağlantıda yeni parola belirlenir.
/// Kullanıcı adı: e-posta → kullanıcı adı e-postayla gönderilir.
/// Hesap var/yok bilgisi sızdırılmaz: yanıt her durumda aynıdır.
/// </summary>
[ApiController]
[Route("api/auth")]
public class AccountRecoveryController(
    UserManager<ApplicationUser> userManager,
    MrvTr.Infrastructure.Email.EmailSender mail,
    IWebHostEnvironment env,
    IConfiguration config) : ControllerBase
{
    public record ForgotPasswordRequest(string? Login);
    public record ForgotUsernameRequest(string? Email);
    public record ResetPasswordRequest(string? UserId, string? Token, string? Password, string? RetypePassword);

    private const string Generic = "If the information provided matches an account, an email has been sent with further instructions.";
    private string PublicUrl => MrvTr.Api.Services.PublicUrl.Resolve(Request, config);   // B26

    [EnableRateLimiting(Security.SensitivePolicy)]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest req)
    {
        var login = (req.Login ?? "").Trim();
        if (login == "") return BadRequest(new { message = "Please enter your username or email." });
        var user = await userManager.FindByNameAsync(login) ?? await userManager.FindByEmailAsync(login);
        string? link = null;
        if (user is { Email: not null })
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            link = $"/#public/reset-password/{Uri.EscapeDataString(user.Id)}/{Uri.EscapeDataString(token)}";
            var url = WebUtility.HtmlEncode(PublicUrl + link);
            await mail.SendAsync(user.Email, new("[MRV-TR] Password reset for MRV-TR", "[MRV-TR] MRV-TR parola sıfırlama"),
                MrvTr.Infrastructure.Email.EmailSender.Dear(user.FullName ?? user.UserName)
                + new MrvTr.Infrastructure.Email.EmailSender.L(
                    "<p>You have requested to reset your password in MRV-TR. In case you have not done so, please ignore this message.</p>"
                    + $"<p>To define a new password, please click <a href=\"{url}\">here</a>.</p>"
                    + $"<p>If the link does not work, copy this address into your browser:<br>{url}</p>",
                    "<p>MRV-TR parolanızı sıfırlamak için talepte bulundunuz. Bu talebi siz yapmadıysanız bu e-postayı dikkate almayınız.</p>"
                    + $"<p>Yeni parola belirlemek için <a href=\"{url}\">buraya</a> tıklayın.</p>"
                    + $"<p>Bağlantı çalışmazsa bu adresi tarayıcınıza kopyalayın:<br>{url}</p>")
                + MrvTr.Infrastructure.Email.EmailSender.AutoFooter);
        }
        // Sıfırlama bağlantısı YALNIZ geliştirmede ekranda gösterilir; canlıda yalnız e-postayla gider
        // (canlıda SMTP eksikse ekrana basmak, kullanıcı adını bilen herkese hesabı devralma imkânı verirdi — H2)
        return Ok(new { message = Generic, resetLink = env.IsDevelopment() ? link : null });
    }

    [EnableRateLimiting(Security.SensitivePolicy)]
    [HttpPost("forgot-username")]
    public async Task<IActionResult> ForgotUsername(ForgotUsernameRequest req)
    {
        var email = (req.Email ?? "").Trim();
        if (email == "") return BadRequest(new { message = "Please enter your email." });
        var user = await userManager.FindByEmailAsync(email);
        if (user is { Email: not null })
            await mail.SendAsync(user.Email, new("[MRV-TR] Username for MRV-TR", "[MRV-TR] MRV-TR kullanıcı adınız"),
                MrvTr.Infrastructure.Email.EmailSender.Dear(user.FullName)
                + new MrvTr.Infrastructure.Email.EmailSender.L($"<p>Your username in MRV-TR is <b>{WebUtility.HtmlEncode(user.UserName ?? "")}</b>.</p>",
                    $"<p>MRV-TR kullanıcı adınız: <b>{WebUtility.HtmlEncode(user.UserName ?? "")}</b></p>")
                + MrvTr.Infrastructure.Email.EmailSender.AutoFooter);
        return Ok(new { message = Generic, username = env.IsDevelopment() ? user?.UserName : null });
    }

    [EnableRateLimiting(Security.SensitivePolicy)]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest req)
    {
        if (string.IsNullOrEmpty(req.Password) || string.IsNullOrEmpty(req.RetypePassword))
            return BadRequest(new { message = "Please fill in the mandatory fields: Password, Retype Password." });
        if (req.Password != req.RetypePassword) return BadRequest(new { message = "The passwords do not match." });
        var user = string.IsNullOrEmpty(req.UserId) ? null : await userManager.FindByIdAsync(req.UserId);
        if (user is null || string.IsNullOrEmpty(req.Token)) return BadRequest(new { message = "This link is invalid or has expired." });
        var result = await userManager.ResetPasswordAsync(user, req.Token, req.Password);
        if (!result.Succeeded)
            return BadRequest(new { message = result.Errors.Any(e => e.Code == "InvalidToken")
                ? "This link is invalid or has expired." : string.Join(" ", result.Errors.Select(e => e.Description)) });
        return Ok(new { message = "Your password has been recorded. You can now log in." });
    }
}
