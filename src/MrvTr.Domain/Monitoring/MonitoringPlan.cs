namespace MrvTr.Domain.Monitoring;

/// <summary>
/// İzleme Planı durumu (rapor Tablo 26). Doğrusal onay akışı:
/// Taslak → Doğrulayıcıda → Değerlendirildi → { Revizyonda | Güncelliğini yitirdi | İdareye sunuldu }.
/// Enum adları ASCII (C# tanımlayıcısı); Türkçe etiket arayüzde eşlenir.
/// </summary>
public enum MonitoringPlanStatus
{
    Taslak = 1,            // şirket hazırlıyor
    Dogrulayicida = 2,     // doğrulayıcıya sunuldu, değerlendirme bekliyor
    Degerlendirildi = 3,   // doğrulayıcı değerlendirmesini tamamladı
    Revizyonda = 4,        // revizyon için şirkete döndü
    GuncelligiYitirdi = 5, // yeni sürüm bununla değiştirdi (üstü örtüldü)
    IdareyeSunuldu = 6,    // yetkili idareye sunuldu (son durum)
    Eskidi = 7,            // THETIS "Outdated": değerlendirmeden 1 yıl sonra (sistem) — yıllık gözden geçirme
    Silindi = 8            // THETIS "Deleted": şirket taslak / revizyondaki planı sildi (kayıt korunur)
}

/// <summary>
/// İzleme Planı (rapor Ek-E "İzleme planı" + "Plan sürümü"; YG-021…027).
/// Gemi × rejim için SÜRÜMLÜ belge; durumu <see cref="MonitoringPlanWorkflow"/> ile ilerler.
/// Yeni sürüm oluşturulunca önceki aktif plan "Güncelliğini yitirdi"ye geçer (sürüm zinciri korunur).
/// </summary>
public class MonitoringPlan
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ShipId { get; set; }
    public Ship Ship { get; set; } = null!;

    /// <summary>Planı hazırlayan ŞİRKET kurumu (sorumluluk dönemi sahibi).</summary>
    public Guid CompanyId { get; set; }
    public Organization Company { get; set; } = null!;

    public Regime Regime { get; set; } = Regime.Mrv;
    public int Version { get; set; } = 1;
    public MonitoringPlanStatus Status { get; set; } = MonitoringPlanStatus.Taslak;

    public string? Title { get; set; }

    /// <summary>THETIS "MP particulars › Creation date" (şirket düzeltebilir; boşsa oluşturma anı).</summary>
    public DateOnly? CreationDate { get; set; }

    /// <summary>Plan bölüm içerikleri (Ship, Owner, Company, Contact, prosedürler…) — anahtar → JSON değer.</summary>
    public string? SectionsJson { get; set; }

    /// <summary>THETIS "MP revision": belge sürümleri (durum değişikliğinde otomatik + "Generate MP document version").</summary>
    public List<MonitoringPlanDocumentVersion> DocumentVersions { get; set; } = new();

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Değişmez durum-olayı günlüğü (geçişler + reddedilen izinsiz denemeler).</summary>
    public List<MonitoringPlanEvent> Events { get; set; } = new();
}

/// <summary>
/// İzleme planı BELGE sürümü (THETIS "MP revision" tablosu): planın o anki içeriğinin anlık görüntüsü.
/// Numara plan içinde artar (1, 2, …; arayüzde "plan sürümü.numara" → 1.01). Gözlem düzenlenebilir,
/// sürüm silinebilir (Deleted=true; kayıt korunur). Durum olaylarından (değişmez) AYRI tutulur.
/// </summary>
public class MonitoringPlanDocumentVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MonitoringPlanId { get; set; }
    public MonitoringPlan MonitoringPlan { get; set; } = null!;
    public int Number { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public MonitoringPlanStatus Status { get; set; }
    public string? UserId { get; set; }
    public string? UserName { get; set; }
    public OrganizationType EntityType { get; set; }
    public string? EntityName { get; set; }
    public string? Observations { get; set; }
    public bool Deleted { get; set; }
    /// <summary>Sürüm anındaki plan içeriği (bölümler + ekipman + kaynaklar; JSON) — eski sürümden Clone için.</summary>
    public string? ContentJson { get; set; }
}

/// <summary>
/// Durum olayı (rapor Ek-E "Durum olayı"; YG-025/026): plan durumundaki HER değişiklik ve
/// HER izinsiz geçiş denemesi burada EKLENİR (değiştirilmez/silinmez). İzinsiz geçiş reddedilir
/// AMA <see cref="Rejected"/>=true olarak kaydedilir → denetim izi (rapor "izinsiz geçiş reddedilir + kaydedilir").
/// </summary>
public class MonitoringPlanEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid MonitoringPlanId { get; set; }
    public MonitoringPlan MonitoringPlan { get; set; } = null!;

    public MonitoringPlanStatus FromStatus { get; set; }
    public MonitoringPlanStatus ToStatus { get; set; }
    /// <summary>Tetikleyici adı (ör. "DogrulayiciyaGonder").</summary>
    public string Trigger { get; set; } = "";

    /// <summary>Eylemi yapan kurum türü (gönderim ≠ doğrulama; Tablo 45).</summary>
    public OrganizationType ActorOrgType { get; set; }
    public string? ActorOrgName { get; set; }
    public string? ActorUserId { get; set; }

    /// <summary>true = izinsiz/geçersiz geçiş denemesi; durum DEĞİŞMEDİ, yalnız kayda geçti.</summary>
    public bool Rejected { get; set; }
    public string? Note { get; set; }

    public DateTime At { get; set; } = DateTime.UtcNow;
}
