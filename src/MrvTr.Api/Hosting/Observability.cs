using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using MrvTr.Infrastructure.Email;
using MrvTr.Infrastructure.Persistence;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace MrvTr.Api.Hosting;

/// <summary>
/// Gözlemlenebilirlik (OpenTelemetry): istek süreleri ve sonuçları, dış çağrılar, .NET çalışma zamanı ve iş ölçümleri
/// (Infrastructure/Telemetry.cs) + dağıtık iz. Yalnız bir toplayıcı tanımlıysa açılır: standart OTEL_EXPORTER_OTLP_ENDPOINT
/// ortam değişkeni (ör. http://otel-collector:4317) ya da Observability:OtlpEndpoint. Tanımlı değilse hiçbir yük getirmez.
/// </summary>
public static class Observability
{
    public static IServiceCollection AddObservability(this IServiceCollection services, IConfiguration config)
    {
        var endpoint = config["OTEL_EXPORTER_OTLP_ENDPOINT"] ?? config["Observability:OtlpEndpoint"];
        if (string.IsNullOrWhiteSpace(endpoint)) return services;
        services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService("mrv-tr", serviceVersion: typeof(Observability).Assembly.GetName().Version?.ToString()))
            .WithTracing(t => t
                .AddAspNetCoreInstrumentation(o => o.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/api/health"))
                .AddHttpClientInstrumentation()
                .AddSource(MrvTr.Infrastructure.Telemetry.Name)
                .AddOtlpExporter(o => o.Endpoint = new Uri(endpoint)))
            .WithMetrics(m => m
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter(MrvTr.Infrastructure.Telemetry.Name)
                .AddOtlpExporter(o => o.Endpoint = new Uri(endpoint)));
        return services;
    }
}

/// <summary>
/// E-posta kuyruğu sağlığı: birikme (1000'den fazla bekleyen ya da en eskisi 1 saatten eski) "Degraded" — sunucu trafikten
/// çıkarılmaz (sorun SMTP'de), ama izleme paneli ve alarm görür. 10 denemede gönderilemeyenler de raporlanır.
/// </summary>
public sealed class EmailOutboxHealthCheck(MrvTrDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken token = default)
    {
        var pending = db.OutgoingEmails.Where(e => e.SentAt == null && e.Attempts < EmailDispatcher.MaxAttempts);
        var count = await pending.CountAsync(token);
        var oldest = await pending.MinAsync(e => (DateTime?)e.CreatedAt, token);
        var dead = await db.OutgoingEmails.CountAsync(e => e.SentAt == null && e.Attempts >= EmailDispatcher.MaxAttempts, token);
        var data = new Dictionary<string, object> { ["pending"] = count, ["failedPermanently"] = dead };
        return count > 1000 || oldest < DateTime.UtcNow.AddHours(-1) || dead > 0
            ? HealthCheckResult.Degraded("Email outbox is backing up or has undeliverable messages.", data: data)
            : HealthCheckResult.Healthy(data: data);
    }
}

/// <summary>
/// Belge deposu (KK-013): dış depoya (disk / S3) ulaşılamıyorsa "Degraded". Belge yükleme / indirme çalışmaz ama sistemin
/// geri kalanı çalışır; yük dengeleyici sunucuyu trafikten çıkarmaz.
/// </summary>
public sealed class DocumentStorageHealthCheck(MrvTr.Infrastructure.Files.IDocumentStorage storage) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken token = default) =>
        await storage.IsAvailableAsync(token)
            ? HealthCheckResult.Healthy(storage.Provider)
            : HealthCheckResult.Degraded($"{storage.Provider} document storage is not reachable");
}
