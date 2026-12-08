using MrvTr.Application.Messaging;
using MrvTr.Infrastructure.Email;
using Microsoft.AspNetCore.RateLimiting;
using MrvTr.Api.Hosting;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Registration;
using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Controllers;

/// <summary>
/// THETIS kayıt akışı (V01 Registration): Registration Disclaimer → User registration form → aktivasyon e-postası
/// (24 saat) → "Activate user account" (kullanıcı adı + parola) → kurum + kullanıcı oluşur.
/// E-posta gönderimi henüz yapılandırılmadı: içerik loglanır; geliştirmede bağlantı yanıtla da döner.
/// </summary>
[ApiController]
[Route("api/registration")]
public class RegistrationController(
    MrvTr.Application.Registration.RegistrationService registration,
    IWebHostEnvironment env,
    IConfiguration config,
    MrvTr.Infrastructure.Email.EmailSender mail,
    ILogger<RegistrationController> log) : ControllerBase
{
    private static readonly MrvTr.Infrastructure.Email.EmailSender.L HelpDesk = new(
        "If you need any further support please contact MRV-TR support team through the email " + MrvTr.Infrastructure.Email.EmailSender.SupportLink,
        "Başka bir desteğe ihtiyaç duyarsanız MRV-TR destek ekibine şu adresten ulaşabilirsiniz: " + MrvTr.Infrastructure.Email.EmailSender.SupportLink);
    private static readonly MrvTr.Infrastructure.Email.EmailSender.L NoReply = new("This is an automatic email and replies will not be received.",
        "Bu e-posta otomatik olarak gönderilmiştir; yanıtlar okunmaz.");

    private string PublicUrl => MrvTr.Api.Services.PublicUrl.Resolve(Request, config);   // B26
    private static string H(string v) => System.Net.WebUtility.HtmlEncode(v);
    public record RegisterRequest(string? Name, string? Email, string? RetypeEmail, string? RegisteringAs, string? Telephone,
        string? Address, string? City, string? Country, bool NotRobot = false, string? Website = null);
    public record ActivateRequest(string? Token, string? Username, string? Password, string? RetypePassword);

    [EnableRateLimiting(Security.SensitivePolicy)]
    [HttpPost]
    public async Task<IActionResult> Register(RegisterRequest req, CancellationToken token)
    {
        var result = await registration.RegisterAsync(new RegisterCommand(req.Name, req.Email, req.RetypeEmail, req.RegisteringAs, req.Telephone,
            req.Address, req.City, req.Country, req.NotRobot, req.Website), token);
        if (!result.IsSuccess) return result.Error!.ToHttp(this);
        var (raw, email, role) = result.Value;

        var link = $"/#public/activate/{raw}";
        // Gizli belirteç içeren bağlantı yalnız geliştirmede loglanır (B21)
        if (env.IsDevelopment())
            log.LogInformation("[MRV-TR] Activation link for MRV-TR registration → {Email}: {Link} (valid 24 hours)", email, link);
        else
            log.LogInformation("[MRV-TR] Activation link for MRV-TR registration → {Email} (valid 24 hours)", email);
        // THETIS "[THETIS-MRV] Activation link for THETIS MRV registration" (Flag State için onay uyarısı kalın)
        // kayıt olan kişinin arayüz dilinde (Türkçe / İngilizce)
        var url = H(PublicUrl + link);
        bool flagState = role == OrganizationType.YetkiliIdare;
        await mail.SendNowAsync(email, new("[MRV-TR] Activation link for MRV-TR registration", "[MRV-TR] MRV-TR kayıt etkinleştirme bağlantısı"),
            new MrvTr.Infrastructure.Email.EmailSender.L(
                "<p>You have received this email because you have registered in MRV-TR. In case you have not done so, please ignore this message.</p>"
                + $"<p>To activate your account, please click <a href=\"{url}\">here</a> and define your password.</p>"
                // e-posta servisi bağlantıyı takip adresine çevirip bozarsa: adres düz metin olarak da (tıklanabilirliği posta istemcisi verir)
                + $"<p>If the link does not work, copy this address into your browser:<br>{url}</p>"
                + "<p>In case the account is not activated within 24 hours, the registration will be automatically discarded and this link will no longer work.</p>"
                + (flagState ? "<p><b>Please, be aware that Flag state accounts will be confirmed by the System Administrator before they can be used.</b></p>" : "")
                + $"<p>{HelpDesk.En}<br>{NoReply.En}</p>",
                "<p>Bu e-postayı MRV-TR'ye kayıt olduğunuz için aldınız. Kayıt olmadıysanız bu e-postayı dikkate almayınız.</p>"
                + $"<p>Hesabınızı etkinleştirmek için <a href=\"{url}\">buraya</a> tıklayıp parolanızı belirleyin.</p>"
                + $"<p>Bağlantı çalışmazsa bu adresi tarayıcınıza kopyalayın:<br>{url}</p>"
                + "<p>Hesap 24 saat içinde etkinleştirilmezse kayıt otomatik olarak silinir ve bu bağlantı geçersiz olur.</p>"
                + (flagState ? "<p><b>Bayrak Devleti hesapları kullanılmadan önce Sistem Yöneticisi tarafından onaylanır.</b></p>" : "")
                + $"<p>{HelpDesk.Tr}<br>{NoReply.Tr}</p>"),
            MrvTr.Infrastructure.Email.EmailSender.RequestLang(Request.Headers[EmailSender.LangHeader].ToString()), token);
        // B11: SMTP hatası yutulmaz — kullanıcı aktivasyon e-postasının gitmediğini öğrenir
        if (mail.LastSendFailed)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "Your registration has been received, but the activation email could not be sent. Please try again later or contact the support team.",
            });
        return Created("", new
        {
            message = "You have successfully created an account in MRV-TR.",
            // H2: bağlantı yalnız geliştirmede ekranda; canlıda yalnız e-postayla (e-posta sunucusu yoksa yukarıda 503)
            activationLink = env.IsDevelopment() ? link : null,
        });
    }

    [HttpGet("activation/{token}")]
    public async Task<IActionResult> Activation(string token, CancellationToken ct)
    {
        var name = await registration.PendingNameAsync(token, ct);
        return name.IsSuccess ? Ok(new { name = name.Value }) : name.Error!.ToHttp(this);
    }

    [EnableRateLimiting(Security.SensitivePolicy)]
    [HttpPost("activate")]
    public async Task<IActionResult> Activate(ActivateRequest req, CancellationToken ct)
    {
        var result = await registration.ActivateAsync(new ActivateCommand(req.Token, req.Username, req.Password, req.RetypePassword), ct);
        if (!result.IsSuccess) return result.Error!.ToHttp(this);
        var reg = result.Value;
        var username = reg.Username;
        log.LogInformation("[MRV-TR] Welcome email → {Email}: account activated, user {User}", reg.Email, username);
        // H47: yeni bayrak devleti başvurusu sistem yöneticisine bildirilir (yasal yetki onayı bekliyor)
        foreach (var adminEmail in reg.AdministratorEmails)
            await mail.SendAsync(adminEmail, new("[MRV-TR] New Flag State account pending confirmation", "[MRV-TR] Onay bekleyen yeni Bayrak Devleti hesabı"),
                new MrvTr.Infrastructure.Email.EmailSender.L(
                    $"<p>{H(reg.Name)} ({H(reg.Email)}) has registered as Flag State representative of {H(reg.Country)} and activated the account.</p>"
                    + "<p>Please confirm or reject the legal mandate in Flag States.</p>",
                    $"<p>{H(reg.Name)} ({H(reg.Email)}), {H(reg.Country)} Bayrak Devleti temsilcisi olarak kayıt oldu ve hesabını etkinleştirdi.</p>"
                    + "<p>Lütfen Bayrak Devletleri ekranından yasal yetkiyi onaylayın ya da reddedin.</p>"), null, ct);
        // THETIS "[THETIS-MRV] Activation confirmation for THETIS MRV"
        await mail.SendAsync(reg.Email, new("[MRV-TR] Activation confirmation for MRV-TR", "[MRV-TR] MRV-TR hesap etkinleştirme onayı"),
            reg.Role == OrganizationType.YetkiliIdare
                ? new MrvTr.Infrastructure.Email.EmailSender.L(
                    $"<p>Dear {H(reg.Name)}</p><p>You have successfully completed your registration process in MRV-TR as representative of a Flag state.</p>"
                    + $"<p>System Administrator has been notified to confirm your legal mandate as representative of {H(reg.Country)}'s flag(s) and you will be informed to this email address during the next days. "
                    + $"Only after confirmation, you will be granted access to the system. {HelpDesk.En}</p><p>{NoReply.En}</p>",
                    $"<p>Sayın {H(reg.Name)}</p><p>MRV-TR'de Bayrak Devleti temsilcisi olarak kayıt işleminizi tamamladınız.</p>"
                    + $"<p>{H(reg.Country)} bayrağının temsilcisi olarak yasal yetkinizin onaylanması için Sistem Yöneticisine bildirim gönderildi; sonuç önümüzdeki günlerde bu e-posta adresine bildirilecek. "
                    + $"Sisteme ancak onaydan sonra erişebilirsiniz. {HelpDesk.Tr}</p><p>{NoReply.Tr}</p>")
                : new MrvTr.Infrastructure.Email.EmailSender.L(
                    $"<p>Dear {H(reg.Name)}</p><p>You have successfully completed your registration process in MRV-TR. You can now log in to the system.</p><p>{HelpDesk.En}</p><p>{NoReply.En}</p>",
                    $"<p>Sayın {H(reg.Name)}</p><p>MRV-TR'de kayıt işleminizi tamamladınız. Artık sisteme giriş yapabilirsiniz.</p><p>{HelpDesk.Tr}</p><p>{NoReply.Tr}</p>"),
            MrvTr.Infrastructure.Email.EmailSender.RequestLang(Request.Headers[EmailSender.LangHeader].ToString()), ct);
        return Ok(new { message = "Your password has been recorded and your account is now activated." });
    }
}
