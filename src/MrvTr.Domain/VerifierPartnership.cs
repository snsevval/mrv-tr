namespace MrvTr.Domain;

public enum PartnershipStatus
{
    Pending = 1,       // şirket istedi, doğrulayıcı yanıtı bekleniyor
    Established = 2,   // doğrulayıcı kabul etti → şirket gemilerine bu doğrulayıcıyı atayabilir
    Rejected = 3,      // doğrulayıcı reddetti
    Cancelled = 4,     // şirket bekleyen isteği geri çekti
    Terminated = 5,    // kurulmuş ortaklık sonlandırıldı
    Revoked = 6,       // doğrulayıcı kurulmuş ortaklığı geri aldı (Revoke) — Re-establish ile yeniden kurulur
}

/// <summary>
/// Doğrulayıcı ortaklığı (THETIS "Verifiers partnerships", rapor Ek-E "Ortaklık"):
/// şirket, Config'te tanımladığı şirket kaydı adına akredite bir doğrulayıcıdan ortaklık ister;
/// doğrulayıcı kabul edince gemi bazında atama yapılabilir. Geçmiş (history) silinmez.
/// </summary>
public class VerifierPartnership
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>İsteyen şirket kurumu.</summary>
    public Guid CompanyId { get; set; }
    public Organization Company { get; set; } = null!;

    /// <summary>Config &gt; Companies kaydının kimliği, numarası ve adı (ISM Company / Shipowner …).</summary>
    public string CompanyRef { get; set; } = "";
    public string CompanyNumber { get; set; } = "";
    public string CompanyName { get; set; } = "";
    public string CompanyCountry { get; set; } = "";

    /// <summary>Sistemde kayıtlı doğrulayıcı kurum (rehberdeki dış doğrulayıcılar için null).</summary>
    public Guid? VerifierId { get; set; }
    public Organization? Verifier { get; set; }

    public string VerifierNumber { get; set; } = "";
    public string VerifierName { get; set; } = "";
    public string VerifierCountry { get; set; } = "";
    public string Accreditation { get; set; } = "";
    public string AccreditationNumber { get; set; } = "";
    public string Nab { get; set; } = "";

    // THETIS "Company partnership details": şirket kaydının künyesi (doğrulayıcı görür)
    public string CompanyNature { get; set; } = "";
    public string CompanyAddress { get; set; } = "";
    public string CompanyPpb { get; set; } = "";

    public PartnershipStatus Status { get; set; } = PartnershipStatus.Pending;
    public string Observation { get; set; } = "";
    public string RequestedByUserId { get; set; } = "";
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RespondedAt { get; set; }

    /// <summary>Şirket "kabul edildi" bilgi bandını kapattı mı.</summary>
    public bool NoticeDismissed { get; set; }

    public List<VerifierPartnershipEvent> Events { get; set; } = [];
}

/// <summary>Partnership history satırı: kim (kullanıcı + taraf), ne yaptı, sonuç durumu, gözlem.</summary>
public class VerifierPartnershipEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PartnershipId { get; set; }
    public VerifierPartnership Partnership { get; set; } = null!;
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string UserId { get; set; } = "";
    public string UserName { get; set; } = "";
    /// <summary>"Company" / "Verifier".</summary>
    public string Entity { get; set; } = "";
    /// <summary>Request / Accept / Reject / Cancel / Terminate / Observation.</summary>
    public string Action { get; set; } = "";
    public PartnershipStatus Status { get; set; }
    public string Observation { get; set; } = "";
}
