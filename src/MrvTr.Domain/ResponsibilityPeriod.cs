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

    /// <summary>THETIS "Nature of the Company" (gemiyle ilişkisi): ISM Company, Shipowner ya da ikisi ("ISM Company, Shipowner").</summary>
    public string? Nature { get; set; }

    /// <summary>THETIS "Company taking responsibility": hesabın Config › Companies'teki şirketi (My Fleet Company sütunu). Boşsa kurum adı.</summary>
    public string? CompanyName { get; set; }
}

/// <summary>
/// THETIS Add ship › "Report ship in wrong company for …": gemiyi talep eden şirket, kapsamın şu anki sahibine bildirir;
/// isteğe bağlı olarak gemi bırakıldığında kendisine e-posta gönderilir.
/// </summary>
public class ShipReleaseRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ShipId { get; set; }
    public Ship Ship { get; set; } = null!;
    public LegalScope Scope { get; set; }
    /// <summary>Talep eden şirket ve kullanıcı.</summary>
    public Guid RequestingCompanyId { get; set; }
    public string RequestedByUserId { get; set; } = "";
    /// <summary>Kapsamın bildirildiği andaki sahibi.</summary>
    public Guid HolderCompanyId { get; set; }
    public bool NotifyOnRelease { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReleasedAt { get; set; }
}
