namespace MrvTr.Domain;

/// <summary>
/// Kurum türü = kullanıcının çalışma alanı (rapor Tablo 41).
/// Hangi Türk kurumunun hangi rolü üstleneceği açık karardır (AK-02); adlar işlevseldir.
/// </summary>
public enum OrganizationType
{
    Sirket = 1,
    Dogrulayici = 2,
    YetkiliIdare = 3,
    SistemYonetimi = 4
}

/// <summary>Kurum içi yetki düzeyi (rapor Tablo 40).</summary>
public enum OrgRole
{
    KurumYoneticisi = 1,
    Hazirlayici = 2,
    Onaylayici = 3,
    SaltOkuyucu = 4
}

/// <summary>Rejim = gemi/seferin tabi olduğu izleme sistemi (rapor Böl.16.6). İlk kapsam: MRV, ETS, DCS (AK-13).</summary>
public enum Regime
{
    Mrv = 1,
    Ets = 2,
    Dcs = 3,
    FuelEu = 4    // FuelEU Maritime (AB 2023/1805) — ayrı izleme planı (THETIS "FEU Monitoring Plan")
}

/// <summary>
/// THETIS yasal kapsam (legal scope): gemi MRV/ETS ve FuelEU kapsamlarında FARKLI şirketlerce üstlenilebilir.
/// MRV/ETS/DCS rejimleri MrvEts kapsamına, FuelEU rejimi FuelEu kapsamına bağlıdır.
/// </summary>
public enum LegalScope
{
    MrvEts = 1,
    FuelEu = 2
}

public static class LegalScopes
{
    public static LegalScope Of(Regime regime) => regime == Regime.FuelEu ? LegalScope.FuelEu : LegalScope.MrvEts;
    public static readonly LegalScope[] All = [LegalScope.MrvEts, LegalScope.FuelEu];
}

/// <summary>
/// Doğrulayıcı yetkisinin durumu (rapor Ek-E "Doğrulayıcı yetkisi(durum)").
/// Bir doğrulayıcı bir gemiye/rejime ancak AKTİF 'Yetkili' durumu varken atanabilir.
/// </summary>
public enum VerifierAuthorizationStatus
{
    Basvuruldu = 1,
    Yetkili = 2,
    AskiyaAlindi = 3,
    Iptal = 4
}
