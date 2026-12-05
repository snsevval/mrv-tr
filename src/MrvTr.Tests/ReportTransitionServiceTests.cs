using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Application.Common;
using MrvTr.Application.Reports;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// Servis katmanı: rapor geçişi HTTP olmadan, doğrudan servisten çağrılır — XML içe aktarım ya da kullanıcı adına
/// çalışan bir ajan bu yolu kullanır ve ekrandakiyle AYNI kurallara tabidir. Bildirim portu sahte bir uygulamayla
/// değiştirilir: e-posta sunucusu olmadan "kime haber verildi?" denetlenir.
/// </summary>
public class ReportTransitionServiceTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private sealed class RecordingNotifier : IReportNotifier
    {
        public List<(Guid ReportId, ErTrigger Trigger)> Sent { get; } = [];
        public Task ReportTransitionedAsync(EmissionReport report, ErTrigger trigger, string? note)
        {
            Sent.Add((report.Id, trigger));
            return Task.CompletedTask;
        }
    }

    private async Task<Guid> CreateDraftReportAsync(string imo, int period)
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = "sirket", password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        var r = await client.PostAsJsonAsync("/api/emission-reports", new { imo, regime = "Mrv", period });
        r.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>Servis ve kullanıcı adına Actor (oturum yok; ajan / içe aktarım böyle gelir).</summary>
    private static async Task<(ReportTransitionService service, Actor actor, MrvTrDbContext db)> ArrangeAsync(
        IServiceScope scope, string userName, RecordingNotifier notifier)
    {
        var db = scope.ServiceProvider.GetRequiredService<MrvTrDbContext>();
        var user = await db.Users.SingleAsync(u => u.UserName == userName);
        var org = await db.Organizations.SingleAsync(o => o.Id == user.OrganizationId);
        var service = new ReportTransitionService(db, scope.ServiceProvider.GetRequiredService<ReportAccess>(),
            scope.ServiceProvider.GetRequiredService<IReportContent>(), notifier);
        return (service, new Actor(user, org), db);
    }

    [Fact]
    public async Task Company_submits_its_report_to_the_verifier_and_the_verifier_is_notified()
    {
        var reportId = await CreateDraftReportAsync("9308182", 2019);
        using var scope = factory.Services.CreateScope();
        var notifier = new RecordingNotifier();
        var (service, sirket, db) = await ArrangeAsync(scope, "sirket", notifier);

        var result = await service.TransitionAsync(sirket, reportId, ErTrigger.Gonder, null);

        Assert.True(result.IsSuccess, result.Error?.ToString());
        Assert.Equal(EmissionReportStatus.Gonderildi, result.Value.Status);
        Assert.Equal([(reportId, ErTrigger.Gonder)], notifier.Sent);
        var events = await db.EmissionReportEvents.AsNoTracking().Where(e => e.EmissionReportId == reportId).ToListAsync();
        var done = Assert.Single(events, e => !e.Rejected && e.Trigger == nameof(ErTrigger.Gonder));
        Assert.NotNull(done.Snapshot);   // B1: gönderilen içerik saklandı
    }

    [Fact]
    public async Task Verifier_cannot_perform_a_company_action_and_the_attempt_is_recorded()
    {
        var reportId = await CreateDraftReportAsync("9126742", 2019);   // doğrulayıcı bu gemiye atanmış: raporu görür
        using var scope = factory.Services.CreateScope();
        var notifier = new RecordingNotifier();
        var (service, dogrulayici, db) = await ArrangeAsync(scope, "dogrulayici", notifier);

        var result = await service.TransitionAsync(dogrulayici, reportId, ErTrigger.Gonder, null);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorKind.Forbidden, result.Error!.Kind);
        Assert.True(result.Error.Recorded);
        Assert.Empty(notifier.Sent);
        var report = await db.EmissionReports.AsNoTracking().SingleAsync(r => r.Id == reportId);
        Assert.Equal(EmissionReportStatus.Taslak, report.Status);
        Assert.Contains(await db.EmissionReportEvents.AsNoTracking().Where(e => e.EmissionReportId == reportId).ToListAsync(),
            e => e.Rejected && e.Trigger == nameof(ErTrigger.Gonder));   // reddedilen deneme denetim izinde
    }

    [Fact]
    public async Task Another_company_does_not_even_learn_that_the_report_exists()
    {
        var reportId = await CreateDraftReportAsync("9127459", 2019);
        using var scope = factory.Services.CreateScope();
        var notifier = new RecordingNotifier();
        var (service, digersirket, db) = await ArrangeAsync(scope, "digersirket", notifier);

        var result = await service.TransitionAsync(digersirket, reportId, ErTrigger.Gonder, null);

        Assert.Equal(ErrorKind.NotFound, result.Error!.Kind);
        // H71: görünmeyen kaydın geçmişine bile yazılmaz (yalnız oluşturma kaydı var, reddedilen deneme yok)
        Assert.DoesNotContain(await db.EmissionReportEvents.AsNoTracking().Where(e => e.EmissionReportId == reportId).ToListAsync(),
            e => e.Trigger == nameof(ErTrigger.Gonder));
    }

    [Fact]
    public async Task Read_only_user_cannot_change_anything()
    {
        var reportId = await CreateDraftReportAsync("9308182", 2018);
        using var scope = factory.Services.CreateScope();
        var (service, sirket, _) = await ArrangeAsync(scope, "sirket", new RecordingNotifier());
        sirket.User.Role = MrvTr.Domain.OrgRole.SaltOkuyucu;   // yalnız bellekteki nesne; kaydedilmez

        var result = await service.TransitionAsync(sirket, reportId, ErTrigger.Gonder, null);

        Assert.Equal(ErrorKind.Forbidden, result.Error!.Kind);
        Assert.False(result.Error.Recorded);
    }
}
