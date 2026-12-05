using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Application.Scheduling;
using MrvTr.Domain;
using MrvTr.Domain.Monitoring;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>Takvime bağlı işler: son tarih hatırlatması, süresi geçen kayıt başvurusunun silinmesi, planın yıllık eskitilmesi.</summary>
public class ScheduledJobsTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private async Task<HttpClient> LoginAsync(string user)
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return client;
    }

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    [Fact]
    public async Task Deadline_reminder_is_sent_once_on_the_reminder_days_only()
    {
        var sirket = await LoginAsync("sirket");
        var period = TurkeyTime.Today.Year - 1;
        (await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9308182", regime = "Mrv", period })).EnsureSuccessStatusCode();
        var deadline = ScheduledJobs.ReportDeadline(period);

        var notReminderDay = await InScopeAsync(sp => sp.GetRequiredService<ScheduledJobs>().SendReportDeadlineRemindersAsync(deadline.AddDays(-8), default));
        var first = await InScopeAsync(sp => sp.GetRequiredService<ScheduledJobs>().SendReportDeadlineRemindersAsync(deadline.AddDays(-7), default));
        var again = await InScopeAsync(sp => sp.GetRequiredService<ScheduledJobs>().SendReportDeadlineRemindersAsync(deadline.AddDays(-7), default));

        Assert.Equal(0, notReminderDay);
        Assert.Equal(1, first);
        Assert.Equal(0, again);   // aynı hatırlatma ikinci kez gitmez
        var messages = await sirket.GetStringAsync("/api/messages");
        Assert.Contains("submission deadline to the Administering Authority in 7 days", messages);
    }

    [Fact]
    public async Task Unactivated_registration_is_removed_after_it_expires()
    {
        var (expired, pending) = (Guid.NewGuid(), Guid.NewGuid());
        await InScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<MrvTrDbContext>();
            db.UserRegistrations.Add(new UserRegistration { Id = expired, Name = "Eski", Email = "eski@example.com", TokenHash = "a", ExpiresAt = DateTime.UtcNow.AddHours(-1) });
            db.UserRegistrations.Add(new UserRegistration { Id = pending, Name = "Yeni", Email = "yeni@example.com", TokenHash = "b", ExpiresAt = DateTime.UtcNow.AddHours(20) });
            return await db.SaveChangesAsync();
        });

        await InScopeAsync(sp => sp.GetRequiredService<ScheduledJobs>().PurgeExpiredRegistrationsAsync(default));

        var ids = await InScopeAsync(sp => sp.GetRequiredService<MrvTrDbContext>().UserRegistrations.Select(r => r.Id).ToListAsync());
        Assert.DoesNotContain(expired, ids);
        Assert.Contains(pending, ids);
    }

    [Fact]
    public async Task Plan_assessed_more_than_a_year_ago_becomes_outdated_by_the_job_not_by_reading()
    {
        var sirket = await LoginAsync("sirket");
        var created = await sirket.PostAsJsonAsync("/api/monitoring-plans", new { imo = "9127459", regime = "Mrv", title = "Eskiyecek" });
        var id = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();
        await InScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<MrvTrDbContext>();
            var plan = await db.MonitoringPlans.SingleAsync(p => p.Id == id);
            plan.Status = MonitoringPlanStatus.Degerlendirildi;
            db.MonitoringPlanEvents.Add(new MonitoringPlanEvent
            {
                MonitoringPlanId = id, FromStatus = MonitoringPlanStatus.Dogrulayicida, ToStatus = MonitoringPlanStatus.Degerlendirildi,
                Trigger = "Degerlendir", ActorOrgType = OrganizationType.Dogrulayici, At = DateTime.UtcNow.AddDays(-400),
            });
            return await db.SaveChangesAsync();
        });

        // okuma artık veritabanına yazmaz
        Assert.Contains("\"status\":\"Degerlendirildi\"", await sirket.GetStringAsync($"/api/monitoring-plans/{id}"));

        await InScopeAsync(async sp => { await sp.GetRequiredService<ScheduledJobs>().RunAllAsync(TurkeyTime.Today, default); return 0; });

        Assert.Contains("\"status\":\"Eskidi\"", await sirket.GetStringAsync($"/api/monitoring-plans/{id}"));
    }
}
