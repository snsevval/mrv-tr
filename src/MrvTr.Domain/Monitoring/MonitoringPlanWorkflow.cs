namespace MrvTr.Domain.Monitoring;

/// <summary>İzleme Planı durum makinesi tetikleyicileri (rapor Tablo 26).</summary>
public enum MpTrigger
{
    DogrulayiciyaGonder, // Taslak / Revizyonda → Doğrulayıcıda   (ŞİRKET)
    Degerlendir,         // Doğrulayıcıda → Değerlendirildi        (DOĞRULAYICI)
    RevizyonIste,        // Doğrulayıcıda → Revizyonda             (DOĞRULAYICI)
    RevizyonaAl,         // Değerlendirildi → Revizyonda           (ŞİRKET: yeni yakıt/kaynak → plan revize)
    IdareyeSun,          // Değerlendirildi → İdareye sunuldu      (ŞİRKET)
    YenidenDogrula,      // Eskidi → Değerlendirildi               (ŞİRKET: "Revalidate" — değişiklik gerekmiyor)
    Sil,                 // Taslak / Revizyonda → Silindi          (ŞİRKET: "Delete")
    Eskit                // Değerlendirildi → Eskidi               (SİSTEM: değerlendirmeden 1 yıl sonra)
}

/// <summary>
/// İzleme Planı durum makinesi (rapor Tablo 26, YG-025). TEK yetkili geçiş kümesi burada tanımlıdır;
/// controller bunun dışında durum değiştiremez. İki değişmez ilke gömülü:
///  (1) yalnız tabloda tanımlı (durum,tetikleyici) çifti geçerlidir — başka her şey reddedilir;
///  (2) her tetikleyiciyi yalnız İLGİLİ kurum türü yapabilir (gönderim ≠ doğrulama; Tablo 45).
/// "Güncelliğini yitirdi" kullanıcı tetikleyicisi değildir: yeni sürüm oluşturulunca otomatik uygulanır.
/// </summary>
public static class MonitoringPlanWorkflow
{
    private static readonly Dictionary<(MonitoringPlanStatus From, MpTrigger Trigger), MonitoringPlanStatus> Map = new()
    {
        { (MonitoringPlanStatus.Taslak,          MpTrigger.DogrulayiciyaGonder), MonitoringPlanStatus.Dogrulayicida },
        { (MonitoringPlanStatus.Revizyonda,      MpTrigger.DogrulayiciyaGonder), MonitoringPlanStatus.Dogrulayicida },
        { (MonitoringPlanStatus.Dogrulayicida,   MpTrigger.Degerlendir),         MonitoringPlanStatus.Degerlendirildi },
        { (MonitoringPlanStatus.Dogrulayicida,   MpTrigger.RevizyonIste),        MonitoringPlanStatus.Revizyonda },
        { (MonitoringPlanStatus.Degerlendirildi, MpTrigger.RevizyonaAl),         MonitoringPlanStatus.Revizyonda },
        { (MonitoringPlanStatus.Degerlendirildi, MpTrigger.IdareyeSun),          MonitoringPlanStatus.IdareyeSunuldu },
        // THETIS izleme planı akışı: yıllık gözden geçirme + silme
        { (MonitoringPlanStatus.Degerlendirildi, MpTrigger.Eskit),               MonitoringPlanStatus.Eskidi },
        { (MonitoringPlanStatus.Eskidi,          MpTrigger.YenidenDogrula),      MonitoringPlanStatus.Degerlendirildi },
        { (MonitoringPlanStatus.Eskidi,          MpTrigger.RevizyonaAl),         MonitoringPlanStatus.Revizyonda },
        { (MonitoringPlanStatus.Taslak,          MpTrigger.Sil),                 MonitoringPlanStatus.Silindi },
        { (MonitoringPlanStatus.Revizyonda,      MpTrigger.Sil),                 MonitoringPlanStatus.Silindi },
    };

    /// <summary>Bu tetikleyiciyi yalnız bu kurum türü yapabilir.</summary>
    public static OrganizationType ActorFor(MpTrigger trigger) => trigger switch
    {
        MpTrigger.Degerlendir or MpTrigger.RevizyonIste => OrganizationType.Dogrulayici,
        MpTrigger.Eskit => OrganizationType.SistemYonetimi,   // kullanıcı tetikleyemez; süre dolunca sistem uygular
        _ => OrganizationType.Sirket,
    };

    /// <summary>(from,trigger) tablо da varsa hedef durumu verir; yoksa false (izinsiz geçiş).</summary>
    public static bool TryNext(MonitoringPlanStatus from, MpTrigger trigger, out MonitoringPlanStatus to)
        => Map.TryGetValue((from, trigger), out to);

    /// <summary>
    /// Onaylayıcı (ya da kurum yöneticisi) ister mi: planı doğrulayıcıya / idareye sunma, değerlendirme, revizyon isteme / açma, yeniden
    /// doğrulama. Taslağı silmek hazırlayıcıya açık; eskitme sistemin işi.
    /// </summary>
    public static bool RequiresApprover(MpTrigger t) => t is not (MpTrigger.Sil or MpTrigger.Eskit);

    /// <summary>Bir durumdan yapılabilecek tüm yetkili tetikleyiciler (arayüz düğmeleri için).</summary>
    public static IEnumerable<MpTrigger> TriggersFrom(MonitoringPlanStatus from)
        => Map.Keys.Where(k => k.From == from && ActorFor(k.Trigger) != OrganizationType.SistemYonetimi).Select(k => k.Trigger);

    /// <summary>Son durumlar — başka geçiş yok.</summary>
    public static bool IsTerminal(MonitoringPlanStatus s)
        => s is MonitoringPlanStatus.IdareyeSunuldu or MonitoringPlanStatus.GuncelligiYitirdi or MonitoringPlanStatus.Silindi;
}
