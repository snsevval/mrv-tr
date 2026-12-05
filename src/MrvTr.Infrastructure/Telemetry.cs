using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace MrvTr.Infrastructure;

/// <summary>
/// İş ölçümleri ve izleri (OpenTelemetry "MrvTr" kaynağı). Toplayıcı yapılandırılmamışsa kayıtlar hiçbir yere gitmez,
/// maliyeti yok denecek kadar azdır. Api/Hosting/Observability.cs dışa aktarır.
/// </summary>
public static class Telemetry
{
    public const string Name = "MrvTr";
    public static readonly ActivitySource Source = new(Name);
    public static readonly Meter Meter = new(Name);

    public static readonly Counter<long> EmailsSent = Meter.CreateCounter<long>("mrvtr.emails.sent", description: "Gönderilen e-posta");
    public static readonly Counter<long> EmailsFailed = Meter.CreateCounter<long>("mrvtr.emails.failed", description: "Başarısız e-posta gönderim denemesi");
    public static readonly Counter<long> ReportTransitions = Meter.CreateCounter<long>("mrvtr.report.transitions", description: "Emisyon raporu geçiş denemesi (trigger, outcome)");
    public static readonly Counter<long> LoginFailures = Meter.CreateCounter<long>("mrvtr.login.failures", description: "Başarısız giriş denemesi");
    public static readonly Counter<long> ConcurrencyConflicts = Meter.CreateCounter<long>("mrvtr.concurrency.conflicts", description: "Eşzamanlı düzenleme çakışması (412)");
    public static readonly Counter<long> DocumentsRejected = Meter.CreateCounter<long>("mrvtr.documents.rejected", description: "Reddedilen belge yüklemesi (reason)");
    public static readonly Counter<long> DocumentContentFailures = Meter.CreateCounter<long>("mrvtr.documents.content_failures", description: "Okunamayan belge içeriği (problem: missing / integrity)");

    /// <summary>Kuyrukta bekleyen e-posta (gönderici her turda günceller).</summary>
    public static long PendingEmails;
    private static readonly ObservableGauge<long> PendingEmailsGauge =
        Meter.CreateObservableGauge("mrvtr.emails.pending", () => Interlocked.Read(ref PendingEmails), description: "Kuyrukta bekleyen e-posta");
}
