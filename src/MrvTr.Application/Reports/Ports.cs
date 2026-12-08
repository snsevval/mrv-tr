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
