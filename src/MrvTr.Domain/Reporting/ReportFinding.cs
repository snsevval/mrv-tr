namespace MrvTr.Domain.Reporting;

/// <summary>THETIS "Misstatements or Non-conformities": bulgu türü (Delegated Regulation 2016/2072 tanımları).</summary>
public enum FindingType { Misstatement = 1, NonConformity = 2 }
public enum FindingStatus { Open = 1, Closed = 2 }

/// <summary>
/// Emisyon raporu bulgusu — şirket ve doğrulayıcı gönüllü olarak kaydeder ve izler (yalnız iki taraf görür).
/// Resmi emisyon raporunun parçası değildir.
/// </summary>
public class ReportFinding
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReportId { get; set; }
    public int Number { get; set; }
    public FindingType Finding { get; set; }
    public string? RegulationReference { get; set; }
    public FindingStatus Status { get; set; } = FindingStatus.Open;
    public string Description { get; set; } = "";
    public DateTime ReportedAt { get; set; } = DateTime.UtcNow;
    public string ReportedBy { get; set; } = "";
    public DateTime? EditedAt { get; set; }
    public string? EditedBy { get; set; }
}
