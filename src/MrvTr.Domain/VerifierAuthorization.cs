namespace MrvTr.Domain;

/// <summary>
/// Doğrulayıcı yetkisi (rapor Ek-E "Doğrulayıcı yetkisi(durum)"): bir doğrulama kuruluşunun
/// belirli bir REJİMDE doğrulama yapma AKREDİTASYONU. Atamadan (VerifierAssignment) ayrıdır:
///  • yetki = kuruluşun o rejimde yetkili olması (idare/sistem yönetimi verir, durumu değişir)
///  • atama = şirketin o kuruluşu kendi gemisine ataması
/// Şirket, yalnız o rejimde AKTİF 'Yetkili' durumu olan bir kuruluşu atayabilir.
/// Zamanlı: durum geçmişi korunur, güncelleme yerine geçerlilik aralığı (rapor Tablo 56).
/// </summary>
public class VerifierAuthorization
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Yetkilendirilen doğrulayıcı kuruluş (Organization.Type = Dogrulayici).</summary>
    public Guid VerifierId { get; set; }
    public Organization Verifier { get; set; } = null!;

    public Regime Regime { get; set; }

    public VerifierAuthorizationStatus Status { get; set; } = VerifierAuthorizationStatus.Basvuruldu;

    public DateOnly StartDate { get; set; }

    /// <summary>null = yetki hâlâ geçerli.</summary>
    public DateOnly? EndDate { get; set; }
}
