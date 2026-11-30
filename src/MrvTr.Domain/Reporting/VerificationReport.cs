namespace MrvTr.Domain.Reporting;

/// <summary>
/// THETIS VR durumu — sistem, VR üretildiği andaki ER durumuna bakar:
/// Draft / Submitted to Verifier / Under Revision → Pending ER Assessment · Not Compliant → Unsatisfactory ·
/// Verified as Satisfactory / Submitted to Commission → Satisfactory.
/// </summary>
public enum VerificationReportStatus { PendingErAssessment = 1, Unsatisfactory = 2, Satisfactory = 3 }

/// <summary>
/// Doğrulama raporu (VR) belge sürümü — doğrulayıcı "Generate VR document version" ile üretir.
/// VR Satisfactory ve DoC issue date girilmişse uygunluk belgesi (DoC, Madde 17) bu sürüme dayanır;
/// DoC raporlama döneminin bitiminden 18 ay sonra (dönem+2 yılı 30 Haziran) sona erer.
/// </summary>
public class VerificationReport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReportId { get; set; }
    public int Version { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = "";
    public string EntityName { get; set; } = "";
    public DateTime EditedAt { get; set; } = DateTime.UtcNow;
    public string EditedBy { get; set; } = "";

    public EmissionReportStatus ErStatus { get; set; }
    public VerificationReportStatus Status { get; set; }

    // Verification Report Particulars
    public string? MpReference { get; set; }
    public bool MpNotInThetis { get; set; }
    public string ErReference { get; set; } = "";
    public DateOnly VrDate { get; set; }
    public string? VrSignatory { get; set; }
    public string? StandardsUsed { get; set; }
    public DateOnly? DocIssueDate { get; set; }
    public DateOnly? DocExpiryDate { get; set; }
    public string? DocSignatory { get; set; }
    /// <summary>FuelEU VR: "FuelEU lead auditor" / "FuelEU auditors" (name, title, first name, surname, job title).</summary>
    public string? LeadAuditor { get; set; }
    public string? Auditors { get; set; }
    public string? Observations { get; set; }

    // Descriptive Elements
    public string? AllIssues { get; set; }
    public string? Procedures { get; set; }
    public string? Changes { get; set; }
    public string? VerificationStatement { get; set; }
    public string? Uncorrected { get; set; }
    public string? Recommendations { get; set; }

    public int Misstatements { get; set; }
    public int NonConformities { get; set; }

    public static VerificationReportStatus StatusFor(EmissionReportStatus er) => er switch
    {
        EmissionReportStatus.OlumsuzSonuclandi => VerificationReportStatus.Unsatisfactory,
        EmissionReportStatus.Dogrulandi or EmissionReportStatus.IdareyeSunuldu or EmissionReportStatus.IdariKararVerildi
            => VerificationReportStatus.Satisfactory,
        _ => VerificationReportStatus.PendingErAssessment,
    };

    /// <summary>DoC geçerlilik sonu: raporlama döneminin bitiminden 18 ay sonra.</summary>
    public static DateOnly DocExpiryFor(int period) => new(period + 2, 6, 30);
}
