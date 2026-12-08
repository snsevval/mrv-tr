namespace MrvTr.Domain.Reporting;

/// <summary>Emisyon Raporu durum makinesi tetikleyicileri (rapor Tablo 57 / Şekil 26, S1–S14).</summary>
public enum ErTrigger
{
    Gonder,                   // S2  Taslak/DüzeltmeIstendi → Gönderildi (ŞİRKET; içerik kilitlenir)
    DogrulamayaBasla,         // S3  Gönderildi → Doğrulamada (DOĞRULAYICI)
    DuzeltmeIste,             // S4  Doğrulamada → DüzeltmeIstendi (DOĞRULAYICI; n+1 açılır)
    OlumsuzSonucla,           // S5  Doğrulamada → OlumsuzSonuçlandı (DOĞRULAYICI)
    Dogrula,                  // S6  Doğrulamada → Doğrulandı (DOĞRULAYICI)
    YenidenDuzenle,           // S7/S8 Olumsuz/Doğrulandı/İdareyeSunuldu → DüzeltmeIstendi (Under Revision) (ŞİRKET; n+1 açılır)
    IdareyeSun,               // S9  Doğrulandı → İdareyeSunuldu (ŞİRKET)
    EkBilgiIste,              // S10 İdareyeSunuldu → İdareyeSunuldu (İDARE; durum değişmez)
    EkBilgiYanitla,           // S11 İdareyeSunuldu → İdareyeSunuldu (ŞİRKET; durum değişmez)
    KararOncesiDuzeltmeIste,  // S12 İdareyeSunuldu → DüzeltmeIstendi (İDARE; n+1 açılır)
    IdariKararVer,            // S13 İdareyeSunuldu → İdariKararVerildi (İDARE)
    KararSonrasiDuzelt        // S14 İdariKararVerildi → Taslak (ŞİRKET; n+1 açılır)
}

/// <summary>
/// Emisyon Raporu durum makinesi (rapor Tablo 57, S1–S14; YG-049…059). Tek yetkili geçiş kümesi.
/// Gömülü değişmez kurallar:
///  • yalnız tabloda tanımlı (durum,tetikleyici) geçerlidir — listelenmeyen geçiş reddedilir (YG-051);
///  • her tetikleyiciyi yalnız ilgili kurum türü yapar (gönderim ≠ doğrulama ≠ idari karar; Tablo 45);
///  • revizyon (n+1) YALNIZ belirli düzeltme geçişlerinde ve BİR KEZ açılır (YG-052);
///  • gönderimde içerik kilitlenir; düzenlenebilir durumlar yalnız Taslak ve DüzeltmeIstendi (YG-050).
/// S1 (yok→Taslak) rapor oluşturmadır; burada tetikleyici değildir.
/// </summary>
public static class EmissionReportWorkflow
{
    private static readonly Dictionary<(EmissionReportStatus From, ErTrigger Trigger), EmissionReportStatus> Map = new()
    {
        { (EmissionReportStatus.Taslak,            ErTrigger.Gonder),                  EmissionReportStatus.Gonderildi },
        { (EmissionReportStatus.DuzeltmeIstendi,   ErTrigger.Gonder),                  EmissionReportStatus.Gonderildi },
        { (EmissionReportStatus.Gonderildi,        ErTrigger.DogrulamayaBasla),        EmissionReportStatus.Dogrulamada },
        // THETIS C18: "Verifier assesses" doğrudan Submitted to verifier üzerinden (Start Verification isteğe bağlı)
        { (EmissionReportStatus.Gonderildi,        ErTrigger.DuzeltmeIste),            EmissionReportStatus.DuzeltmeIstendi },
        { (EmissionReportStatus.Gonderildi,        ErTrigger.OlumsuzSonucla),          EmissionReportStatus.OlumsuzSonuclandi },
        { (EmissionReportStatus.Gonderildi,        ErTrigger.Dogrula),                 EmissionReportStatus.Dogrulandi },
        { (EmissionReportStatus.Dogrulamada,       ErTrigger.DuzeltmeIste),            EmissionReportStatus.DuzeltmeIstendi },
        { (EmissionReportStatus.Dogrulamada,       ErTrigger.OlumsuzSonucla),          EmissionReportStatus.OlumsuzSonuclandi },
        { (EmissionReportStatus.Dogrulamada,       ErTrigger.Dogrula),                 EmissionReportStatus.Dogrulandi },
        // THETIS C18: "Company Revises ER" → Under Revision (Not Compliant / Verified as Satisfactory / Submitted to Commission)
        { (EmissionReportStatus.OlumsuzSonuclandi, ErTrigger.YenidenDuzenle),          EmissionReportStatus.DuzeltmeIstendi },
        { (EmissionReportStatus.Dogrulandi,        ErTrigger.YenidenDuzenle),          EmissionReportStatus.DuzeltmeIstendi },
        { (EmissionReportStatus.IdareyeSunuldu,    ErTrigger.YenidenDuzenle),          EmissionReportStatus.DuzeltmeIstendi },
        { (EmissionReportStatus.Dogrulandi,        ErTrigger.IdareyeSun),              EmissionReportStatus.IdareyeSunuldu },
        { (EmissionReportStatus.IdareyeSunuldu,    ErTrigger.EkBilgiIste),             EmissionReportStatus.IdareyeSunuldu },
        { (EmissionReportStatus.IdareyeSunuldu,    ErTrigger.EkBilgiYanitla),          EmissionReportStatus.IdareyeSunuldu },
        { (EmissionReportStatus.IdareyeSunuldu,    ErTrigger.KararOncesiDuzeltmeIste), EmissionReportStatus.DuzeltmeIstendi },
        { (EmissionReportStatus.IdareyeSunuldu,    ErTrigger.IdariKararVer),           EmissionReportStatus.IdariKararVerildi },
        { (EmissionReportStatus.IdariKararVerildi, ErTrigger.KararSonrasiDuzelt),      EmissionReportStatus.Taslak },
    };

    /// <summary>Bu tetikleyiciyi yalnız bu kurum türü yapabilir.</summary>
    public static OrganizationType ActorFor(ErTrigger t) => t switch
    {
        ErTrigger.DogrulamayaBasla or ErTrigger.DuzeltmeIste or ErTrigger.OlumsuzSonucla or ErTrigger.Dogrula
            => OrganizationType.Dogrulayici,
        ErTrigger.EkBilgiIste or ErTrigger.KararOncesiDuzeltmeIste or ErTrigger.IdariKararVer
            => OrganizationType.YetkiliIdare,
        _ => OrganizationType.Sirket,
    };

    /// <summary>Bu geçiş yeni revizyon (n+1) açar mı? (S4, S7/S8, S12, S14 — YG-052).</summary>
    public static bool OpensRevision(ErTrigger t) => t is
        ErTrigger.DuzeltmeIste or ErTrigger.YenidenDuzenle or
        ErTrigger.KararOncesiDuzeltmeIste or ErTrigger.KararSonrasiDuzelt;

    /// <summary>Rapor geçiş kodu (S-nnn) — olay günlüğü/izlenebilirlik için.</summary>
    public static string StepCode(EmissionReportStatus from, ErTrigger t) => (from, t) switch
    {
        (EmissionReportStatus.Taslak, ErTrigger.Gonder) => "S2",
        (EmissionReportStatus.DuzeltmeIstendi, ErTrigger.Gonder) => "S2",
        (_, ErTrigger.DogrulamayaBasla) => "S3",
        (_, ErTrigger.DuzeltmeIste) => "S4",
        (_, ErTrigger.OlumsuzSonucla) => "S5",
        (_, ErTrigger.Dogrula) => "S6",
        (EmissionReportStatus.OlumsuzSonuclandi, ErTrigger.YenidenDuzenle) => "S7",
        (EmissionReportStatus.Dogrulandi, ErTrigger.YenidenDuzenle) => "S8",
        (EmissionReportStatus.IdareyeSunuldu, ErTrigger.YenidenDuzenle) => "S8",
        (_, ErTrigger.IdareyeSun) => "S9",
        (_, ErTrigger.EkBilgiIste) => "S10",
        (_, ErTrigger.EkBilgiYanitla) => "S11",
        (_, ErTrigger.KararOncesiDuzeltmeIste) => "S12",
        (_, ErTrigger.IdariKararVer) => "S13",
        (_, ErTrigger.KararSonrasiDuzelt) => "S14",
        _ => "",
    };

    public static bool TryNext(EmissionReportStatus from, ErTrigger trigger, out EmissionReportStatus to)
        => Map.TryGetValue((from, trigger), out to);

    /// <summary>
    /// Onaylayıcı (ya da kurum yöneticisi) ister mi: raporu bir sonraki aşamaya taşıyan bağlayıcı her işlem — gönderme, revizyon açma,
    /// doğrulama sonucu, idareye sunma, ek bilgi talebi / yanıtı, idari karar. Doğrulamaya başlamak hazırlayıcıya (incelemeci) açık.
    /// </summary>
    public static bool RequiresApprover(ErTrigger t) => t != ErTrigger.DogrulamayaBasla;

    public static IEnumerable<ErTrigger> TriggersFrom(EmissionReportStatus from)
        => Map.Keys.Where(k => k.From == from).Select(k => k.Trigger);

    public static bool IsTerminal(EmissionReportStatus s)
        => !Map.Keys.Any(k => k.From == s);
}
