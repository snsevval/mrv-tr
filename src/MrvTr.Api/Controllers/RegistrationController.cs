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
    MrvTrDbContext db,
    UserManager<ApplicationUser> userManager,
    IWebHostEnvironment env,
    IConfiguration config,
    MrvTr.Infrastructure.Email.EmailSender mail,
    MrvTr.Application.Messaging.MessageBoard board,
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

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static OrganizationType? ParseRole(string? v) => v switch
    {
        "Company" => OrganizationType.Sirket,
        "Verifier" => OrganizationType.Dogrulayici,
        "Flag State" => OrganizationType.YetkiliIdare,
        _ => null,
    };

    [EnableRateLimiting(Security.SensitivePolicy)]
    [HttpPost]
    public async Task<IActionResult> Register(RegisterRequest req, CancellationToken token)
    {
        // gizli bal küpü alanı (otomatik doldurulursa reddedilir)
        if (!string.IsNullOrEmpty(req.Website))
            return UnprocessableEntity(new { message = "Please confirm that you are not a robot." });

        string T(string? v) => (v ?? "").Trim();
        var missing = new List<string>();
        if (T(req.Name) == "") missing.Add("Name");
        if (T(req.Email) == "") missing.Add("Email");
        if (T(req.RetypeEmail) == "") missing.Add("Retype email");
        var role = ParseRole(req.RegisteringAs);
        if (role is null) missing.Add("Registering as");
        if (T(req.Telephone) == "") missing.Add("Telephone");
        if (T(req.Address) == "") missing.Add("Address");
        if (T(req.City) == "") missing.Add("City");
        if (T(req.Country) == "") missing.Add("Country");
        // H3: boş formda önce eksik alanlar listelenir; robot onayı sonra istenir
        if (missing.Count > 0)
            return UnprocessableEntity(new { message = $"Please fill in the mandatory fields: {string.Join(", ", missing)}." });
        if (!req.NotRobot)
            return UnprocessableEntity(new { message = "Please confirm that you are not a robot." });
        // H8: telefon yalnız rakam, boşluk, +, -, ( ) içerir (en fazla 40 karakter)
        if (!System.Text.RegularExpressions.Regex.IsMatch(T(req.Telephone), @"^\+?[0-9 ()\-]{1,40}$"))
            return UnprocessableEntity(new { message = "Please enter a valid telephone number (digits, spaces, +, - and brackets only)." });

        var email = T(req.Email);
        if (!MailAddress.TryCreate(email, out _) || email.Length > 256)
            return UnprocessableEntity(new { message = "Please enter a valid email address." });
        if (!string.Equals(email, T(req.RetypeEmail), StringComparison.OrdinalIgnoreCase))
            return UnprocessableEntity(new { message = "The email addresses do not match." });
        if (T(req.Name).Length > 200 || T(req.Telephone).Length > 40 || T(req.Address).Length > 500 || T(req.City).Length > 200 || T(req.Country).Length > 100)
            return UnprocessableEntity(new { message = "One or more fields are too long." });
        if (await userManager.FindByEmailAsync(email) is not null)
            return Conflict(new { message = "A user account with this email already exists." });
        // THETIS: her ülke için yalnız bir kayıtlı (self register) Flag State kullanıcısı; diğerlerini o kullanıcı oluşturur
        var country = T(req.Country);
        // H45: kayıtlı hesap kadar, başka e-postayla açılmış ve süresi dolmamış BEKLEYEN başvuru da ülkeyi tutar
        var now = DateTime.UtcNow;
        // H45: ulusal Yetkili İdarenin ülkesi (MRV-TR'de Türkiye) için ayrıca Bayrak Devleti hesabı açılmaz; o bayrağın gemilerini idare izler
        var authorityCountry = config["App:AuthorityCountry"] ?? "Türkiye";
        if (role == OrganizationType.YetkiliIdare && string.Equals(country, authorityCountry, StringComparison.OrdinalIgnoreCase))
            return Conflict(new { message = $"Ships flying the flag of {country} are overseen by the national Administering Authority. A Flag State account cannot be registered for {country}." });
        if (role == OrganizationType.YetkiliIdare && (await db.Organizations.AnyAsync(o => o.Type == OrganizationType.YetkiliIdare && o.Country == country, token)
                || await db.UserRegistrations.AnyAsync(r => r.RegisteringAs == OrganizationType.YetkiliIdare && r.Country == country
                    && r.ActivatedAt == null && r.ExpiresAt > now && r.Email != email, token)))
            return Conflict(new { message = $"A Flag State account for {country} is already registered. Only one self registered account is allowed per country; please contact your country's self registered user to create an account for you." });

        var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        // aynı e-postanın bekleyen eski kayıtları geçersiz olur
        var old = await db.UserRegistrations.Where(r => r.Email == email && r.ActivatedAt == null).ToListAsync(token);
        foreach (var o in old) o.ExpiresAt = DateTime.UtcNow;
        db.UserRegistrations.Add(new UserRegistration
        {
            Name = T(req.Name), Email = email, RegisteringAs = role!.Value, Telephone = T(req.Telephone),
            Address = T(req.Address), City = T(req.City), Country = T(req.Country), TokenHash = Hash(raw),
        });
        await db.SaveChangesAsync(token);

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
        var reg = await Pending(token, ct);
        return reg is null
            ? NotFound(new { message = "This activation link is invalid or has expired." })
            : Ok(new { name = reg.Name });
    }

    [EnableRateLimiting(Security.SensitivePolicy)]
    [HttpPost("activate")]
    public async Task<IActionResult> Activate(ActivateRequest req, CancellationToken ct)
    {
        var reg = await Pending(req.Token ?? "", ct);
        if (reg is null) return NotFound(new { message = "This activation link is invalid or has expired." });
        var username = (req.Username ?? "").Trim();
        if (username.Length is < 3 or > 50)
            return UnprocessableEntity(new { message = "Username must be between 3 and 50 characters." });
        if (string.IsNullOrEmpty(req.Password) || req.Password != req.RetypePassword)
            return UnprocessableEntity(new { message = "The passwords do not match." });
        if (await userManager.FindByNameAsync(username) is not null)
            return Conflict(new { message = "This username is already taken." });

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // H45: etkinleştirme anında da ülke başına tek bayrak devleti (aynı anda açılmış iki başvuru ikisi de etkinleşemez)
        if (reg.RegisteringAs == OrganizationType.YetkiliIdare
            && await db.Organizations.AnyAsync(o => o.Type == OrganizationType.YetkiliIdare && o.Country == reg.Country, ct))
            return Conflict(new { message = $"A Flag State account for {reg.Country} is already registered. Only one self registered account is allowed per country." });
        var org = new Organization
        {
            Type = reg.RegisteringAs, Name = reg.Name, Address = reg.Address, City = reg.City, Country = reg.Country,
            // kurum bilgileri (şirket / doğrulayıcı / akreditasyon) ayrıca kaydedilir;
            // Flag State: sistem yöneticisi yasal yetkiyi onaylayana kadar giriş yapılamaz
            IsApproved = false,
        };
        db.Organizations.Add(org);
        await db.SaveChangesAsync(ct);

        var user = new ApplicationUser
        {
            UserName = username, Email = reg.Email, EmailConfirmed = true, FullName = reg.Name, PhoneNumber = reg.Telephone,
            OrganizationId = org.Id, Role = OrgRole.KurumYoneticisi,
        };
        var created = await userManager.CreateAsync(user, req.Password);
        if (!created.Succeeded)
            return UnprocessableEntity(new { message = string.Join(" ", created.Errors.Select(e => e.Description)) });

        await userManager.AddClaimsAsync(user, [
            new System.Security.Claims.Claim(MrvTr.Application.Configuration.ConfigService.ClaimPrefix + "address", reg.Address),
            new System.Security.Claims.Claim(MrvTr.Application.Configuration.ConfigService.ClaimPrefix + "city", reg.City),
            new System.Security.Claims.Claim(MrvTr.Application.Configuration.ConfigService.ClaimPrefix + "country", reg.Country),
        ]);
        reg.ActivatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        log.LogInformation("[MRV-TR] Welcome email → {Email}: account activated, user {User}", reg.Email, username);
        // H47: yeni bayrak devleti başvurusu sistem yöneticisine bildirilir (yasal yetki onayı bekliyor)
        if (reg.RegisteringAs == OrganizationType.YetkiliIdare)
            foreach (var adminEmail in await db.Users.Where(u => u.Email != null
                    && db.Organizations.Any(o => o.Id == u.OrganizationId && o.Type == OrganizationType.SistemYonetimi)).Select(u => u.Email!).ToListAsync(ct))
                await mail.SendAsync(adminEmail, new("[MRV-TR] New Flag State account pending confirmation", "[MRV-TR] Onay bekleyen yeni Bayrak Devleti hesabı"),
                    new MrvTr.Infrastructure.Email.EmailSender.L(
                        $"<p>{H(reg.Name)} ({H(reg.Email)}) has registered as Flag State representative of {H(reg.Country)} and activated the account.</p>"
                        + "<p>Please confirm or reject the legal mandate in Flag States.</p>",
                        $"<p>{H(reg.Name)} ({H(reg.Email)}), {H(reg.Country)} Bayrak Devleti temsilcisi olarak kayıt oldu ve hesabını etkinleştirdi.</p>"
                        + "<p>Lütfen Bayrak Devletleri ekranından yasal yetkiyi onaylayın ya da reddedin.</p>"), null, ct);
        if (reg.RegisteringAs == OrganizationType.YetkiliIdare)
            await board.ToUsersAsync(await db.Users.Where(u => db.Organizations.Any(o => o.Id == u.OrganizationId && o.Type == OrganizationType.SistemYonetimi))
                .Select(u => u.Id).ToListAsync(ct), MessageLevel.Warning,
                $"New Flag State account pending confirmation: {reg.Name} ({reg.Country}).", "#private/flagstates");
        // THETIS "[THETIS-MRV] Activation confirmation for THETIS MRV"
        await mail.SendAsync(reg.Email, new("[MRV-TR] Activation confirmation for MRV-TR", "[MRV-TR] MRV-TR hesap etkinleştirme onayı"),
            reg.RegisteringAs == OrganizationType.YetkiliIdare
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

    private Task<UserRegistration?> Pending(string token, CancellationToken ct)
    {
        var hash = Hash(token);
        var now = DateTime.UtcNow;
        return db.UserRegistrations.FirstOrDefaultAsync(r => r.TokenHash == hash && r.ActivatedAt == null && r.ExpiresAt > now, ct);
    }
}
