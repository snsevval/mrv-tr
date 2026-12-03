using System.Net;
using System.Net.Mail;

namespace MrvTr.Api.Services;

/// <summary>
/// THETIS-MRV e-postaları ("[THETIS-MRV] Activation link…", "Activation confirmation…", …).
/// Email:Smtp:Host yapılandırılmışsa SMTP ile gönderilir; yoksa içerik loglanır (geliştirme / kurulum öncesi).
/// Yapılandırma: Email:Smtp:Host, Port (587), User, Password, EnableSsl (true), From (no-reply adresi).
/// </summary>
public class EmailSender(IConfiguration config, ILogger<EmailSender> log, IHostEnvironment? env = null)
{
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
        new[] { config["App:SupportEmail"], config["Email:Smtp:From"] }.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "support@mrv-tr.local");

    public virtual async Task SendAsync(string to, string subject, string htmlBody, CancellationToken token = default)
    {
        htmlBody = htmlBody.Replace(Support, SupportAddress);
        if (!Configured)
        {
            // Canlıda e-posta sunucusu yoksa gönderim başarısız sayılır: kullanıcıya "e-posta gitti" denmez (B11)
            LastSendFailed = env?.IsDevelopment() != true;
            // İçerik (aktivasyon / sıfırlama belirteçleri) yalnız geliştirmede loglanır; canlıda yalnız alıcı ve konu (B21, H2)
            if (env?.IsDevelopment() == true)
                log.LogInformation("[THETIS-MRV] email (SMTP not configured, not sent) → {To} · {Subject}\n{Body}", to, subject, htmlBody);
            else
                log.LogWarning("[THETIS-MRV] email not sent (SMTP not configured) → {To} · {Subject}", to, subject);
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
            using var msg = new MailMessage(config["Email:Smtp:From"] ?? "no-reply@mrv-tr.local", to, subject, htmlBody) { IsBodyHtml = true };
            // Brevo bağlantı/açılma takibi kapalı: aktivasyon ve sıfırlama bağlantıları takip adresine çevrilmeden doğrudan gitsin
            foreach (var h in new[] { "X-Mailin-Track", "X-Mailin-Track-Clicks", "X-Mailin-Track-Links", "X-Mailin-Track-Opens" })
                msg.Headers.Add(h, "0");
            await client.SendMailAsync(msg, token);
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException)
        {
            // e-posta hatası kaydı engellemez; loglanır ve çağırana bildirilir (B11)
            LastSendFailed = true;
            log.LogError(ex, "[THETIS-MRV] email could not be sent → {To} · {Subject}", to, subject);
        }
    }
}
