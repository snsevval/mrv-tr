using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MrvTr.Application.Messaging;
using MrvTr.Application.Plans;
using MrvTr.Domain;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Scheduling;

/// <summary>
/// Takvime bağlı işler — bir kullanıcının ekranı açmasını beklemeden çalışır:
///  • değerlendirmesinin üzerinden 1 yıl geçen izleme planı "Eskidi" olur (eskiden her okuma isteğinde yazılıyordu);
///  • 24 saatte etkinleştirilmeyen kayıt başvurusu silinir (kullanıcıya verilen söz + KVKK veri en aza indirme);
///  • idareye sunulmamış MRV raporu için son tarihe 30, 14, 7 ve 1 gün kala şirkete hatırlatma (her biri bir kez);
///  • belgeler dış depodaysa kaydı silinmiş belgenin depoda kalan dosyası silinir (KK-013).
/// </summary>
public sealed class ScheduledJobs(MrvTrDbContext db, MonitoringPlanService plans, MessageBoard board,
    MrvTr.Application.Configuration.DocumentStore documents, ILogger<ScheduledJobs> log)
{
    public static readonly int[] ReminderDays = [30, 14, 7, 1];

    /// <summary>MRV raporunun Yetkili İdareye sunulması için son gün: 2024 ve sonrası dönemler 31 Mart, öncesi 30 Nisan.</summary>
    public static DateOnly ReportDeadline(int period) => period >= 2024 ? new DateOnly(period + 1, 3, 31) : new DateOnly(period + 1, 4, 30);

    public async Task RunAllAsync(DateOnly today, CancellationToken token)
    {
        await plans.OutdateExpiredAsync();
        var purged = await PurgeExpiredRegistrationsAsync(token);
        var reminded = await SendReportDeadlineRemindersAsync(today, token);
        if (purged + reminded > 0) log.LogInformation("Scheduled jobs: {Purged} expired registrations removed, {Reminded} deadline reminders sent", purged, reminded);
        await documents.SweepOrphansAsync(token);
    }

    public Task<int> PurgeExpiredRegistrationsAsync(CancellationToken token)
    {
        var now = DateTime.UtcNow;
        return db.UserRegistrations.Where(r => r.ActivatedAt == null && r.ExpiresAt < now).ExecuteDeleteAsync(token);
    }

    public async Task<int> SendReportDeadlineRemindersAsync(DateOnly today, CancellationToken token)
    {
        var period = today.Year - 1;
        var daysLeft = ReportDeadline(period).DayNumber - today.DayNumber;
        if (!ReminderDays.Contains(daysLeft)) return 0;
        var pending = await db.EmissionReports.AsNoTracking().Include(r => r.Ship)
            .Where(r => r.Regime == Regime.Mrv && r.Period == period
                && r.Status != EmissionReportStatus.IdareyeSunuldu && r.Status != EmissionReportStatus.IdariKararVerildi)
            .Select(r => new { r.Id, r.CompanyId, r.Ship.Name, r.Ship.Imo }).ToListAsync(token);
        var sent = 0;
        foreach (var r in pending)
        {
            var key = $"er-deadline:{r.Id}:{daysLeft}";
            // aynı hatırlatma ikinci kez gitmez (birden fazla sunucu ya da yeniden çalıştırma)
            var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "ScheduledNotices" ("Key", "SentAt") VALUES ({key}, {DateTime.UtcNow}) ON CONFLICT ("Key") DO NOTHING
                """, token);
            if (inserted == 0) continue;
            await board.ToOrganizationAsync(r.CompanyId, MessageLevel.Warning,
                $"Emission report {r.Name} (IMO {r.Imo}) {period}: submission deadline to the Administering Authority in {daysLeft} day{(daysLeft == 1 ? "" : "s")} ({ReportDeadline(period):dd/MM/yyyy}).",
                $"#private/ereports/{r.Id}");
            sent++;
        }
        return sent;
    }
}

/// <summary>Zamanlanmış işleri saatte bir çalıştırır (Jobs:Enabled, Jobs:IntervalMinutes). İlk çalışma açılıştan kısa süre sonra.</summary>
public sealed class ScheduledJobRunner(IServiceScopeFactory scopes, IConfiguration config, ILogger<ScheduledJobRunner> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue("Jobs:Enabled", true)) return;
        var interval = TimeSpan.FromMinutes(Math.Max(1, config.GetValue("Jobs:IntervalMinutes", 60)));
        try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); } catch (OperationCanceledException) { return; }
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ScheduledJobs>().RunAllAsync(TurkeyTime.Today, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Scheduled jobs failed");
            }
            try { await Task.Delay(interval, stoppingToken); } catch (OperationCanceledException) { break; }
        }
    }
}
