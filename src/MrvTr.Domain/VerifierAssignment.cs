namespace MrvTr.Domain;

/// <summary>
/// Doğrulayıcı ataması: Gemi × Doğrulayıcı × rejim × tarih (rapor Şekil 23, YG-016).
/// Bir DOĞRULAYICININ bir gemiye/rejime erişim hakkı yalnız bu atamayla doğar;
/// atama kapsamı dışındaki gemiyi göremez (rapor YG-060).
/// </summary>
public class VerifierAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ShipId { get; set; }
    public Ship Ship { get; set; } = null!;

    /// <summary>Atanan doğrulayıcı kuruluş (Organization.Type = Dogrulayici).</summary>
    public Guid VerifierId { get; set; }
    public Organization Verifier { get; set; } = null!;

    public Regime Regime { get; set; }

    public DateOnly StartDate { get; set; }

    /// <summary>Yarı-açık aralık [StartDate, EndDate): bu tarihten itibaren atama yok. null = hâlâ geçerli.</summary>
    public DateOnly? EndDate { get; set; }
}
