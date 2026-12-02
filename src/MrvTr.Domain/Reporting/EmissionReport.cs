namespace MrvTr.Domain.Reporting;

/// <summary>
/// Emisyon Raporu durumu (rapor Tablo 57, Şekil 26). S1–S14 GEÇİŞLERİNİN uğradığı 8 durum.
/// Düzenlenebilir durumlar yalnız Taslak ve DüzeltmeIstendi'dir (gönderimde içerik kilitlenir, YG-050).
/// Enum adları ASCII (C# tanımlayıcısı); Türkçe etiket arayüzde eşlenir.
/// </summary>
public enum EmissionReportStatus
{
    Taslak = 1,              // düzenlenebilir
    Gonderildi = 2,          // doğrulayıcıya sunuldu — içerik KİLİTLİ
    Dogrulamada = 3,         // doğrulama sürüyor
    DuzeltmeIstendi = 4,     // düzeltme için şirkette (n+1 taslağı açık) — düzenlenebilir
    OlumsuzSonuclandi = 5,   // olumsuz VR (revizyon kendiliğinden açılmaz)
    Dogrulandi = 6,          // olumlu VR
    IdareyeSunuldu = 7,      // yetkili idareye sunuldu
    IdariKararVerildi = 8    // idari karar verildi
}

/// <summary>
/// Emisyon Raporu (rapor Ek-E "Rapor" + "Rapor revizyonu"; YG-049…059). Gemi × rejim × dönem için
/// SÜRÜMLÜ (revizyonlu) belge. İçerik gönderimde kilitlenir; düzeltme/yeniden düzenleme n+1 revizyonu
/// açar (YG-052: yalnız yetkili düzeltmede ve bir kez). Durum yalnız <see cref="EmissionReportWorkflow"/>
/// üzerinden ilerler. <see cref="Total"/> dönemdeki sefer hesap kayıtlarından (M3) türetilir.
/// </summary>
public class EmissionReport
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ShipId { get; set; }
    public Ship Ship { get; set; } = null!;

    public Guid CompanyId { get; set; }
    public Organization Company { get; set; } = null!;

    public Regime Regime { get; set; } = Regime.Mrv;
    /// <summary>Raporlama dönemi (yıl).</summary>
    public int Period { get; set; }
    /// <summary>FuelEU kısmi raporlama ("Partial reporting not covering the full Reporting Period"): dönem içi başlangıç/bitiş.</summary>
    public DateOnly? PartialFrom { get; set; }
    public DateOnly? PartialTo { get; set; }
    /// <summary>FuelEU rapor içeriği (gemi/şirket anlık görüntüsü, rüzgâr/buz parametreleri, Totals düzeltmeleri, gönüllü bilgiler) — JSON.</summary>
    public string? ContentJson { get; set; }

    /// <summary>FuelEU ICB girdileri (Energy GHG Intensity sağ taraf; doğrulayıcı düzeltir) — JSON.</summary>
    public string? IcbInputsJson { get; set; }
    /// <summary>Revizyon numarası (n). n+1 yalnız yetkili düzeltmede açılır (YG-052).</summary>
    public int Revision { get; set; } = 1;

    public EmissionReportStatus Status { get; set; } = EmissionReportStatus.Taslak;

    /// <summary>Dönem emisyon toplamı (t) — ilgili rejimin sefer hesap kayıtlarından türetilir.</summary>
    public decimal Total { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Değişmez durum-olayı günlüğü (S1–S14 geçişleri + reddedilen izinsiz denemeler; yalnız eklenir).</summary>
    public List<EmissionReportEvent> Events { get; set; } = new();

    /// <summary>İçerik düzenlenebilir mi? (gönderimde kilitlenir — YG-050).</summary>
    public bool IsEditable => Status is EmissionReportStatus.Taslak or EmissionReportStatus.DuzeltmeIstendi;
}

/// <summary>
/// Durum olayı (rapor Ek-E "Durum olayı(S1–S14; yalnız eklenir)"; YG-051). Her geçiş ve her izinsiz
/// deneme burada EKLENİR. İzinsiz/listelenmeyen geçiş reddedilir AMA <see cref="Rejected"/>=true kaydedilir.
/// </summary>
public class EmissionReportEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid EmissionReportId { get; set; }
    public EmissionReport EmissionReport { get; set; } = null!;

    public EmissionReportStatus FromStatus { get; set; }
    public EmissionReportStatus ToStatus { get; set; }
    /// <summary>Tetikleyici adı (ör. "Dogrula").</summary>
    public string Trigger { get; set; } = "";
    /// <summary>Rapor geçiş kodu (S1…S14).</summary>
    public string StepCode { get; set; } = "";
    /// <summary>Bu geçişten SONRAKİ revizyon numarası.</summary>
    public int RevisionAfter { get; set; }

    public OrganizationType ActorOrgType { get; set; }
    public string? ActorOrgName { get; set; }
    public string? ActorUserId { get; set; }

    public bool Rejected { get; set; }
    public string? Note { get; set; }

    /// <summary>
    /// B1: bu olay anındaki raporun DEĞİŞMEZ içerik görüntüsü (JSON: toplam, durum, revizyon, içerik, ekipman,
    /// kaynaklar, gemi/şirket). Belge sürümü ve başarılı durum geçişlerinde yazılır; sonradan güncellenmez.
    /// </summary>
    public string? Snapshot { get; set; }

    public DateTime At { get; set; } = DateTime.UtcNow;
}
