using System.Net;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Infrastructure.Email;

/// <summary>
/// Gönderilmeyi bekleyen e-posta (outbox). İşlemle AYNI veritabanı işleminde yazılır: işlem geri alınırsa e-posta da geri
/// alınır, işlem tamamlanırsa e-posta kaybolmaz. <see cref="EmailDispatcher"/> arka planda gönderir, hata olursa yeniden dener.
/// </summary>
public class OutgoingEmail
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string To { get; set; } = "";
    public string Subject { get; set; } = "";
    public string HtmlBody { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int Attempts { get; set; }
    public DateTime NextAttemptAt { get; set; } = DateTime.UtcNow;
    public DateTime? SentAt { get; set; }
    public string? LastError { get; set; }
}

/// <summary>E-postayı fiilen ileten taşıyıcı (SMTP). Testlerde sahte taşıyıcı takılır.</summary>
public interface IEmailTransport
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken token);
}

public sealed class SmtpEmailTransport(IConfiguration config) : IEmailTransport
{
    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken token)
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
}

/// <summary>
/// Kuyruktaki e-postaları gönderen arka plan işçisi. Birden fazla sunucu çalışırken aynı e-posta iki kez gönderilmez
/// (FOR UPDATE SKIP LOCKED). Başarısız gönderim artan aralıklarla (1, 2, 4 … en çok 60 dk) yeniden denenir; 10 denemeden sonra bırakılır.
/// </summary>
public sealed class EmailDispatcher(IServiceScopeFactory scopes, IConfiguration config, ILogger<EmailDispatcher> log) : BackgroundService
{
    public const int MaxAttempts = 10;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(1, config.GetValue("Email:Outbox:PollSeconds", 5)));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await DispatchOnceAsync(scope.ServiceProvider, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Email outbox dispatch failed");
            }
            try { await Task.Delay(interval, stoppingToken); } catch (OperationCanceledException) { break; }
        }
    }

    /// <summary>Gönderim zamanı gelmiş e-postaları bir kez gönderir; gönderilen sayısını döndürür.</summary>
    public static async Task<int> DispatchOnceAsync(IServiceProvider services, CancellationToken token, int batch = 20)
    {
        var db = services.GetRequiredService<MrvTrDbContext>();
        var transport = services.GetRequiredService<IEmailTransport>();
        var log = services.GetRequiredService<ILogger<EmailDispatcher>>();
        var now = DateTime.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var due = await db.OutgoingEmails.FromSqlInterpolated($"""
            SELECT * FROM "OutgoingEmails"
            WHERE "SentAt" IS NULL AND "Attempts" < {MaxAttempts} AND "NextAttemptAt" <= {now}
            ORDER BY "CreatedAt" LIMIT {batch} FOR UPDATE SKIP LOCKED
            """).ToListAsync(token);
        var sent = 0;
        foreach (var email in due)
        {
            try
            {
                await transport.SendAsync(email.To, email.Subject, email.HtmlBody, token);
                email.SentAt = DateTime.UtcNow;
                email.LastError = null;
                sent++;
                Telemetry.EmailsSent.Add(1);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                email.Attempts++;
                Telemetry.EmailsFailed.Add(1);
                email.LastError = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message;
                email.NextAttemptAt = DateTime.UtcNow.AddMinutes(Math.Min(60, Math.Pow(2, email.Attempts - 1)));
                log.LogWarning("Email to {To} failed (attempt {Attempt}/{Max}): {Error}", email.To, email.Attempts, MaxAttempts, email.LastError);
            }
        }
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        Interlocked.Exchange(ref Telemetry.PendingEmails,
            await db.OutgoingEmails.LongCountAsync(e => e.SentAt == null && e.Attempts < MaxAttempts, token));
        return sent;
    }
}
