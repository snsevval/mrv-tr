using Microsoft.Extensions.DependencyInjection;
using MrvTr.Application.Administration;
using MrvTr.Application.Configuration;
using MrvTr.Application.Emissions;
using MrvTr.Application.Fleet;
using MrvTr.Application.Partnerships;
using MrvTr.Application.Messaging;
using MrvTr.Application.Plans;
using MrvTr.Application.Reports;

namespace MrvTr.Application;

/// <summary>Servis katmanının DI kaydı. Port uygulamaları (bildirim) Api katmanında kaydedilir.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ReportAccess>();
        services.AddScoped<ReportContent>();
        services.AddScoped<ReportTransitionService>();
        services.AddScoped<ReportQueries>();
        services.AddScoped<ReportCommands>();
        services.AddScoped<ReportTables>();
        services.AddScoped<ReportFindings>();
        services.AddScoped<ReportIcb>();
        services.AddScoped<ReportVerification>();
        services.AddScoped<MonitoringPlanService>();
        services.AddScoped<FleetService>();
        services.AddScoped<PortCatalog>();
        services.AddScoped<ShipQueryService>();
        services.AddScoped<ConfigService>();
        services.AddScoped<MrvTr.Application.Registration.RegistrationService>();
        services.AddScoped<CompanyConfigService>();
        services.AddScoped<DocumentService>();
        services.AddScoped<DocumentStore>();
        services.AddScoped<AccreditationService>();
        services.AddScoped<PartnershipService>();
        services.AddScoped<AdminUserService>();
        services.AddScoped<RegimeProfileService>();
        services.AddScoped<FlagStateService>();
        services.AddScoped<MessageService>();
        services.AddScoped<EmissionService>();
        services.AddScoped<AuditQueryService>();

        // Takvime bağlı işler (plan eskitme, kayıt temizliği, son tarih hatırlatmaları)
        services.AddScoped<MrvTr.Application.Scheduling.ScheduledJobs>();
        services.AddHostedService<MrvTr.Application.Scheduling.ScheduledJobRunner>();
        return services;
    }
}
