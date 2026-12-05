using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MrvTr.Infrastructure.Email;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// E-posta kuyruğu (outbox): e-posta işlemle aynı veritabanı işleminde kuyruğa yazılır, arka planda gönderilir,
/// geçici SMTP hatasında yeniden denenir; işlem geri alınırsa e-posta da gitmez.
/// </summary>
public class EmailOutboxTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private sealed class FakeTransport : IEmailTransport
    {
        public List<(string To, string Subject)> Sent { get; } = [];
        public int FailNext { get; set; }
        public Task SendAsync(string to, string subject, string htmlBody, CancellationToken token)
        {
            if (FailNext > 0) { FailNext--; throw new System.Net.Mail.SmtpException("Geçici SMTP hatası"); }
            Sent.Add((to, subject));
            return Task.CompletedTask;
        }
    }

    private (IServiceProvider services, FakeTransport transport) Host()
    {
        var transport = new FakeTransport();
        var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            foreach (var d in s.Where(d => d.ServiceType == typeof(IEmailTransport)).ToList()) s.Remove(d);
            s.AddSingleton<IEmailTransport>(transport);
        }));
        _ = app.CreateClient();
        return (app.Services, transport);
    }

    /// <summary>SMTP tanımlı, gerçek (kuyruğa yazan) gönderici.</summary>
    private static EmailSender Sender(MrvTrDbContext db) => new(
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Email:Smtp:Host"] = "smtp.example.test" }).Build(),
        NullLogger<EmailSender>.Instance, null, db);

    [Fact]
    public async Task Email_is_queued_then_sent_in_the_background()
    {
        var (services, transport) = Host();
        var subject = "Kuyruk " + Guid.NewGuid();
        await using (var scope = services.CreateAsyncScope())
            await Sender(scope.ServiceProvider.GetRequiredService<MrvTrDbContext>()).SendAsync("alici@example.com", subject, "<p>x</p>");

        await using (var scope = services.CreateAsyncScope())
        {
            var queued = await scope.ServiceProvider.GetRequiredService<MrvTrDbContext>().OutgoingEmails.SingleAsync(e => e.Subject == subject);
            Assert.Null(queued.SentAt);   // istek SMTP'yi beklemedi
        }

        await using (var scope = services.CreateAsyncScope())
            await EmailDispatcher.DispatchOnceAsync(scope.ServiceProvider, CancellationToken.None);

        Assert.Contains(transport.Sent, m => m.Subject == subject);
        await using (var scope = services.CreateAsyncScope())
            Assert.NotNull((await scope.ServiceProvider.GetRequiredService<MrvTrDbContext>().OutgoingEmails.SingleAsync(e => e.Subject == subject)).SentAt);
    }

    [Fact]
    public async Task Temporary_smtp_failure_is_retried_later()
    {
        var (services, transport) = Host();
        var subject = "Yeniden deneme " + Guid.NewGuid();
        await using (var scope = services.CreateAsyncScope())
            await Sender(scope.ServiceProvider.GetRequiredService<MrvTrDbContext>()).SendAsync("alici@example.com", subject, "<p>x</p>");

        transport.FailNext = 1;
        await using (var scope = services.CreateAsyncScope())
            await EmailDispatcher.DispatchOnceAsync(scope.ServiceProvider, CancellationToken.None);
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MrvTrDbContext>();
            var failed = await db.OutgoingEmails.SingleAsync(e => e.Subject == subject);
            Assert.Null(failed.SentAt);
            Assert.Equal(1, failed.Attempts);
            Assert.True(failed.NextAttemptAt > DateTime.UtcNow);   // hemen değil, bir süre sonra
            failed.NextAttemptAt = DateTime.UtcNow.AddSeconds(-1);   // bekleme süresini atla
            await db.SaveChangesAsync();
        }

        await using (var scope = services.CreateAsyncScope())
            await EmailDispatcher.DispatchOnceAsync(scope.ServiceProvider, CancellationToken.None);
        Assert.Contains(transport.Sent, m => m.Subject == subject);
    }

    [Fact]
    public async Task Rolled_back_operation_sends_no_email()
    {
        var (services, _) = Host();
        var subject = "Geri alınan " + Guid.NewGuid();
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MrvTrDbContext>();
            await using var tx = await db.Database.BeginTransactionAsync();
            await Sender(db).SendAsync("alici@example.com", subject, "<p>x</p>");
            await tx.RollbackAsync();
        }

        await using (var scope = services.CreateAsyncScope())
            Assert.False(await scope.ServiceProvider.GetRequiredService<MrvTrDbContext>().OutgoingEmails.AnyAsync(e => e.Subject == subject));
    }
}
