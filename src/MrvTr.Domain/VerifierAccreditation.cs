namespace MrvTr.Domain;

/// <summary>
/// THETIS akreditasyon durumu — sistem yöneticisi NAB'a danışarak belirler (sistem içi; resmi durum değildir).
///  • Accredited    : şirket ortaklık kurabilir · doğrulayıcı MP/ER'yi görür · MP değerlendirir / ER doğrular
///  • Pending       : ortaklık + görüntüleme var; değerlendirme / doğrulama yok
///  • NotConfirmed / Suspended / Withdrawn : hiçbiri
/// </summary>
public enum AccreditationStatus
{
    Accredited = 1,
    Pending = 2,
    NotConfirmed = 3,
    Suspended = 4,
    Withdrawn = 5,
}

/// <summary>
/// Doğrulayıcı kurumunun akreditasyon kaydı (THETIS Config › Verifiers › Edit › Accreditations).
/// Doğrulayıcı girer (Number, NAB, Date, Observations, Active); durumu sistem yöneticisi atar.
/// Bir kurumda yalnız bir kayıt aktiftir; etkin durum aktif kaydın durumudur.
/// </summary>
public class VerifierAccreditation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid VerifierId { get; set; }
    public Organization Verifier { get; set; } = null!;

    public string Number { get; set; } = "";
    public string Nab { get; set; } = "";
    public DateOnly AccreditationDate { get; set; }
    public string? Observations { get; set; }

    /// <summary>null = sistem yöneticisi henüz belirlemedi.</summary>
    public AccreditationStatus? Status { get; set; }
    public bool IsActive { get; set; }

    /// <summary>E2: kayıt silinmez, pasifleştirilir (hatalı / geçersiz kayıt). Pasif kayıt hiçbir hesaplamada sayılmaz; geri alınabilir.</summary>
    public DateTime? DeactivatedAt { get; set; }
    public string? DeactivatedBy { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>"Save and notify": sistem yöneticisine bildirildiği an (bildirilmezse yönetici haberdar olmaz).</summary>
    public DateTime? NotifiedAt { get; set; }

    public List<AccreditationStatusEvent> Events { get; set; } = [];
}

/// <summary>THETIS "Accreditation Status history": Date, User, Entity (Verifier / System Admin), Accreditation status.</summary>
public class AccreditationStatusEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AccreditationId { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string UserName { get; set; } = "";
    public string Entity { get; set; } = "";
    public AccreditationStatus? Status { get; set; }
}
