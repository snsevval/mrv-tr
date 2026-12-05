using Microsoft.Extensions.DependencyInjection;
using MrvTr.Application.Reports;

namespace MrvTr.Application;

/// <summary>Servis katmanının DI kaydı. Port uygulamaları (bildirim, içerik) Api katmanında kaydedilir.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ReportAccess>();
        services.AddScoped<ReportTransitionService>();
        return services;
    }
}
