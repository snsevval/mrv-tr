namespace MrvTr.Domain;

public enum PartnershipStatus
{
    Pending = 1,     // şirket istedi, doğrulayıcı yanıtı bekleniyor
    Accepted = 2,    // doğrulayıcı kabul etti → şirket gemilerine bu doğrulayıcıyı atayabilir
    Rejected = 3,    // doğrulayıcı reddetti
    Cancelled = 4,   // şirket iptal etti
}

/// <summary>
/// Doğrulayıcı ortaklığı (THETIS "Verifiers partnerships", rapor Ek-E "Ortaklık"):
/// şirket, Config'te tanımladığı şirket kaydı adına akredite bir doğrulayıcıdan ortaklık ister;
/// doğrulayıcı kabul edince gemi bazında atama yapılabilir.
/// </summary>
public class VerifierPartnership
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>İsteyen şirket kurumu.</summary>
    public Guid CompanyId { get; set; }
    public Organization Company { get; set; } = null!;

    /// <summary>Config &gt; Companies kaydının kimliği ve adı (ISM Company / Shipowner …).</summary>
    public string CompanyRef { get; set; } = "";
    public string CompanyName { get; set; } = "";

    /// <summary>Sistemde kayıtlı doğrulayıcı kurum (rehberdeki dış doğrulayıcılar için null).</summary>
    public Guid? VerifierId { get; set; }
    public Organization? Verifier { get; set; }

    public string VerifierNumber { get; set; } = "";
    public string VerifierName { get; set; } = "";
    public string VerifierCountry { get; set; } = "";
    public string Accreditation { get; set; } = "";

    public PartnershipStatus Status { get; set; } = PartnershipStatus.Pending;
    public string RequestedByUserId { get; set; } = "";
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RespondedAt { get; set; }

    /// <summary>Şirket "kabul edildi" bilgi bandını kapattı mı.</summary>
    public bool NoticeDismissed { get; set; }
}
