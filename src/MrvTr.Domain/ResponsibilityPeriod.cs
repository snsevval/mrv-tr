namespace MrvTr.Domain;

/// <summary>
/// Sorumluluk dönemi: Gemi × Şirket × tarih (rapor Şekil 23, YG-014/015).
/// Bir ŞİRKETİN bir gemiye erişim hakkı bu dönemle doğar; dönem bitince erişim kalkar, geçmiş korunur.
/// </summary>
public class ResponsibilityPeriod
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ShipId { get; set; }
    public Ship Ship { get; set; } = null!;

    /// <summary>Sorumlu şirket (Organization.Type = Sirket).</summary>
    public Guid CompanyId { get; set; }
    public Organization Company { get; set; } = null!;

    /// <summary>Yasal kapsam (MRV/ETS veya FuelEU). Her kapsam için ayrı dönem kaydı tutulur.</summary>
    public LegalScope Scope { get; set; } = LegalScope.MrvEts;

    public DateOnly StartDate { get; set; }

    /// <summary>Yarı-açık aralık [StartDate, EndDate): bu tarihten itibaren sorumluluk yok. null = hâlâ sürüyor.</summary>
    public DateOnly? EndDate { get; set; }
}
