using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Infrastructure.Email;

/// <summary>
/// THETIS-MRV e-postaları ("[THETIS-MRV] Activation link…", "Activation confirmation…", …).
/// Email:Smtp:Host yapılandırılmışsa SMTP ile gönderilir; yoksa içerik loglanır (geliştirme / kurulum öncesi).
/// Yapılandırma: Email:Smtp:Host, Port (587), User, Password, EnableSsl (true), From (no-reply adresi).
/// </summary>
public class EmailSender(IConfiguration config, ILogger<EmailSender> log, IHostEnvironment? env = null, MrvTrDbContext? db = null)
{
    /// <summary>İki dilli e-posta metni. Alıcının dili kullanıcı ayarından (mrv:lang) gelir; bilinmiyorsa Türkçe.</summary>
    public sealed record L(string En, string Tr)
    {
        public string For(string lang) => lang == "en" ? En : Tr;
        public static L operator +(L a, L b) => new(a.En + b.En, a.Tr + b.Tr);
        public static implicit operator L(string s) => new(s, s);
    }
    public const string LangClaim = "mrv:lang";
    public const string DeactivatedClaim = "mrv:deactivated";
    /// <summary>İsteği yapanın arayüz dili (X-Mrv-Lang): kayıt, parola ve aktivasyon e-postaları için.</summary>
    public const string LangHeader = "X-Mrv-Lang";
    /// <param name="header">İsteğin X-Mrv-Lang başlığı (Api katmanı okur).</param>
    public static string RequestLang(string? header) => string.Equals(header, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "tr";
    public static string H(string? s) => WebUtility.HtmlEncode(s ?? "");
    public static L Dear(string? name) => new($"<p>Dear {H(name)}</p>", $"<p>Sayın {H(name)}</p>");
    public static L NoReply => new("<p>This is an automatic email and replies will not be received.</p>",
        "<p>Bu e-posta otomatik olarak gönderilmiştir; yanıtlar okunmaz.</p>");
    public static L SupportLine => new("<p>For additional support please contact the MRV-TR support team through the email " + SupportLink + "</p>",
        "<p>Destek için MRV-TR destek ekibine şu adresten ulaşabilirsiniz: " + SupportLink + "</p>");
    public static L AutoFooter => new("<p>This is an automatically generated email, please do not reply. For additional support please contact the MRV-TR support team through the email " + SupportLink + "</p>",
        "<p>Bu e-posta otomatik olarak gönderilmiştir, lütfen yanıtlamayınız. Destek için MRV-TR destek ekibine şu adresten ulaşabilirsiniz: " + SupportLink + "</p>");

    /// <summary>Alıcının dilinde gönderir (lang verilirse o dilde). Kurum yöneticisinin pasifleştirdiği kullanıcıya e-posta gitmez (E2).</summary>
    public async Task SendAsync(string to, L subject, L htmlBody, string? lang = null, CancellationToken token = default)
    {
        var (userLang, active) = await RecipientAsync(to);
        if (!active) return;
        var l = lang ?? userLang;
        await SendAsync(to, subject.For(l), htmlBody.For(l), token);
    }

    protected virtual async Task<(string lang, bool active)> RecipientAsync(string email)
    {
        if (db is null) return ("tr", true);
        var norm = email.Trim().ToUpperInvariant();
        var id = await db.Users.AsNoTracking().Where(u => u.NormalizedEmail == norm).Select(u => u.Id).FirstOrDefaultAsync();
        if (id is null) return ("tr", true);
        var claims = await db.UserClaims.AsNoTracking().Where(c => c.UserId == id && (c.ClaimType == LangClaim || c.ClaimType == DeactivatedClaim))
            .Select(c => new { c.ClaimType, c.ClaimValue }).ToListAsync();
        return (claims.Any(c => c.ClaimType == LangClaim && c.ClaimValue == "en") ? "en" : "tr", !claims.Any(c => c.ClaimType == DeactivatedClaim));
    }

    public bool Configured => !string.IsNullOrWhiteSpace(config["Email:Smtp:Host"]);
    /// <summary>B11: son gönderim SMTP hatasıyla başarısız oldu mu? (istek başına servis; çağıran kullanıcıya bildirir)</summary>
    public bool LastSendFailed { get; private set; }

    /// <summary>
    /// H70: e-postalardaki destek adresi yer tutucusu; gönderimde App:SupportEmail (yoksa gönderen adres) ile değiştirilir.
    /// THETIS'in (EMSA) adresi MRV-TR e-postalarında kullanılmaz.
    /// </summary>
    public const string Support = "{{support-email}}";
    public const string SupportLink = "<a href=\"mailto:" + Support + "\">" + Support + "</a>";
    private string SupportAddress => WebUtility.HtmlEncode(
        new[] { config["App:SupportEmail"], config["Email:Smtp:From"] }.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "destek@mrv-tr.local");

    public virtual async Task SendAsync(string to, string subject, string htmlBody, CancellationToken token = default)
    {
        htmlBody = htmlBody.Replace(Support, SupportAddress);
        if (!Configured)
        {
            // Canlıda e-posta sunucusu yoksa gönderim başarısız sayılır: kullanıcıya "e-posta gitti" denmez (B11)
            LastSendFailed = env?.IsDevelopment() != true;
            // İçerik (aktivasyon / sıfırlama belirteçleri) yalnız geliştirmede loglanır; canlıda yalnız alıcı ve konu (B21, H2)
            if (env?.IsDevelopment() == true)
                log.LogInformation("[MRV-TR] email (SMTP not configured, not sent) → {To} · {Subject}\n{Body}", to, subject, htmlBody);
            else
                log.LogWarning("[MRV-TR] email not sent (SMTP not configured) → {To} · {Subject}", to, subject);
            return;
        }
        try
        {
            using var client = new SmtpClient(config["Email:Smtp:Host"], int.TryParse(config["Email:Smtp:Port"], out var p) ? p : 587)
            {
                EnableSsl = !string.Equals(config["Email:Smtp:EnableSsl"], "false", StringComparison.OrdinalIgnoreCase),
            };
            if (!string.IsNullOrEmpty(config["Email:Smtp:User"]))
                client.Credentials = new NetworkCredential(config["Email:Smtp:User"], config["Email:Smtp:Password"]);
            // Türkçe karakterler (ı, ş, ğ …) konu ve gövdede bozulmasın
            using var msg = new MailMessage(config["Email:Smtp:From"] ?? "no-reply@mrv-tr.local", to, subject, htmlBody)
            {
                IsBodyHtml = true, BodyEncoding = System.Text.Encoding.UTF8, SubjectEncoding = System.Text.Encoding.UTF8, HeadersEncoding = System.Text.Encoding.UTF8,
            };
            // Brevo bağlantı/açılma takibi kapalı: aktivasyon ve sıfırlama bağlantıları takip adresine çevrilmeden doğrudan gitsin
            foreach (var h in new[] { "X-Mailin-Track", "X-Mailin-Track-Clicks", "X-Mailin-Track-Links", "X-Mailin-Track-Opens" })
                msg.Headers.Add(h, "0");
            await client.SendMailAsync(msg, token);
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException)
        {
            // e-posta hatası kaydı engellemez; loglanır ve çağırana bildirilir (B11)
            LastSendFailed = true;
            log.LogError(ex, "[MRV-TR] email could not be sent → {To} · {Subject}", to, subject);
        }
    }
}
