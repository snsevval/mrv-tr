using MrvTr.Domain.Reporting;

namespace MrvTr.Application.Reports;

/// <summary>
/// Rapor durum değiştirdiğinde ilgili kişilere haber verir (e-posta + mesaj panosu).
/// Kalıcı bir sınır: bugün Api'deki e-posta / pano servisleriyle karşılanır; sağlamlaştırmanın sonraki adımında
/// "outbox" ile değiştirilecek (bildirim aynı işlemde kaydedilir, arka planda gönderilir, kaybolmaz).
/// </summary>
public interface IReportNotifier
{
    Task ReportTransitionedAsync(EmissionReport report, ErTrigger trigger, string? note);
}

/// <summary>
/// Raporun içeriğine dair hesaplar: anlık kopya ve "dayandığı veri değişti mi?" denetimi.
/// GEÇİCİ sınır: yıllık emisyon kaydını okuyan kod henüz Filo controller'ında; o kod servis katmanına taşınınca
/// (sağlamlaştırma, servis katmanı 4. parça) bu arayüz kaldırılıp uygulaması doğrudan buraya alınacak.
/// </summary>
public interface IReportContent
{
    /// <summary>B1: raporun o anki tam içeriği (durum geçişinde saklanır, sonradan değişmez).</summary>
    Task<string> SnapshotAsync(EmissionReport report);

    /// <summary>B25: rapor oluşturulduktan sonra dayandığı veri değiştiyse kullanıcıya gösterilecek açıklama; güncelse null.</summary>
    Task<string?> StaleReasonAsync(EmissionReport report);
}
