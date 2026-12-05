using MrvTr.Domain.Reporting;

namespace MrvTr.Application.Reports;

/// <summary>Doğrulama raporu (VR) ve uygunluk belgesinin (DoC) rapora göre geçerliliği.</summary>
public static class VerificationRules
{
    /// <summary>Revizyon açan geçişler: bunlardan sonra önceki VR / DoC güncel değildir (H41).</summary>
    public static readonly string[] RevisionTriggers = [nameof(ErTrigger.YenidenDuzenle), nameof(ErTrigger.DuzeltmeIste)];

    /// <summary>Raporun doğrulanmış sayıldığı durumlar.</summary>
    public static readonly EmissionReportStatus[] VerifiedStatuses =
        [EmissionReportStatus.Dogrulandi, EmissionReportStatus.IdareyeSunuldu, EmissionReportStatus.IdariKararVerildi];

    /// <summary>DoC durumu: yalnız uygun VR'de; güncel değilse "Invalid", süresi geçtiyse "Expired".</summary>
    public static string? DocStatusFor(VerificationReport? v, bool current, DateOnly today) =>
        v is { Status: VerificationReportStatus.Satisfactory, DocIssueDate: not null }
            ? !current ? "Invalid" : v.DocExpiryDate >= today ? "Valid" : "Expired"
            : null;
}
