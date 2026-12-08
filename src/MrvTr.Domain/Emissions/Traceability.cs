using MrvTr.Domain.Activity;

namespace MrvTr.Domain.Emissions;

/// <summary>
/// Rejim profili (rapor Tablo 39, Ek-E; YG-081/082): bir rejimin SÜRÜMLÜ kural/yöntem/faktör
/// parametre kümesi. İki adımlı onay (hazırlayan ≠ onaylayan). Geçmiş hesaplar kendi profil
/// sürümüne bağlı kalır → profil değişse de eski rapor aynı sonucu verir (YG-044).
/// </summary>
public class RegimeProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Regime Regime { get; set; }
    public int Version { get; set; } = 1;

    /// <summary>Kural sürümü (ör. "MRV-2024.1").</summary>
    public string RuleVersion { get; set; } = "";
    /// <summary>Hesaplama yöntemi (yazılım) sürümü (ör. "EmissionCalculator-1.0").</summary>
    public string MethodVersion { get; set; } = "";
    /// <summary>Emisyon faktörü kaynağı (ör. "AB 2023/2776 Ek I A.2").</summary>
    public string FactorSource { get; set; } = "";
    public decimal GwpCh4 { get; set; } = EmissionCalculator.GwpCh4;
    public decimal GwpN2o { get; set; } = EmissionCalculator.GwpN2o;

    public DateOnly ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }

    // İki adımlı onay (YG-081): hazırlayan ve onaylayan FARKLI kullanıcılar
    public string? PreparedBy { get; set; }
    public string? ApprovedBy { get; set; }
    /// <summary>Onaylandı (hesapta kullanılabilir). <see cref="Status"/> ile birlikte tutulur.</summary>
    public bool Approved { get; set; }

    /// <summary>Yaşam döngüsü: Taslak → Onay bekliyor → Onaylandı (ya da Reddedildi). Yürürlük ve "yerini yenisine bıraktı" tarihten çıkar.</summary>
    public ProfileStatus Status { get; set; } = ProfileStatus.Approved;
    public DateTime? PreparedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? RejectReason { get; set; }
    /// <summary>Değişikliğin hukuki dayanağı / notu (ör. "AB 2024/xxx, Ek I").</summary>
    public string? LegalBasis { get; set; }

    /// <summary>
    /// Hesap değerleri (yakıt faktörleri, metan kayması, kapsam oranları, ETS geçiş oranları, CH₄–N₂O yılı, buz indirimi; JSON).
    /// Boşsa bugünkü mevzuat değerleri (<see cref="EmissionRules.Default"/>). GWP <see cref="GwpCh4"/> / <see cref="GwpN2o"/>'da.
    /// </summary>
    public string? ParametersJson { get; set; }

    /// <summary>Profilin hesap değerleri.</summary>
    public EmissionRules Rules()
    {
        var gwp = new EmissionCalculator.Gwp(GwpCh4, GwpN2o);
        return ParametersJson is null ? EmissionRules.Default.WithGwp(gwp) : EmissionRules.FromJson(ParametersJson, gwp);
    }
}

/// <summary>Rejim profili sürümünün durumu (rapor Ek A.5.4).</summary>
public enum ProfileStatus
{
    /// <summary>Değerler giriliyor; hesapta kullanılmaz.</summary>
    Draft = 1,
    /// <summary>Hazırlayan gönderdi; taslak kilitli, karşılaştırma açık.</summary>
    PendingApproval = 2,
    /// <summary>Onaylayan gerekçeyle geri çevirdi (düzeltme yeni taslakla).</summary>
    Rejected = 3,
    /// <summary>Hazırlayandan farklı kişi onayladı; geçerlilik tarihinden itibaren hesapta kullanılır.</summary>
    Approved = 4,
}

/// <summary>
/// Girdi anlık görüntüsü (rapor Ek-E; YG-042): hesap ANINDAKİ girdinin DEĞİŞMEZ kopyası
/// (yakıt satırları + yıl/buz) ve özet değeri (SHA-256). Kaynak veri sonradan düzeltilse bile
/// eski hesap bu görüntüden aynı sonucu yeniden üretir.
/// </summary>
public class InputSnapshot
{
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>JSON: { fuels:[{fuelKey,mass,machine,category,redII}], etsYear, iceClass }.</summary>
    public string Payload { get; set; } = "";
    /// <summary>Payload'ın SHA-256 özeti (hex).</summary>
    public string Hash { get; set; } = "";
    public DateTime CapturedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Hesaplama kaydı (rapor Ek-E; YG-041/043/045): bir sefer × rejim için DEĞİŞMEZ sonuç.
/// Kullanılan rejim profili sürümüne ve girdi anlık görüntüsüne bağlıdır; dönem ve
/// kapsam dayanağını taşır. Yeniden hesap AYRI kayıt olur (YG-044).
/// </summary>
public class CalculationRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid VoyageId { get; set; }
    public Voyage Voyage { get; set; } = null!;

    public Regime Regime { get; set; }

    public Guid RegimeProfileId { get; set; }
    public RegimeProfile RegimeProfile { get; set; } = null!;

    public Guid InputSnapshotId { get; set; }
    public InputSnapshot InputSnapshot { get; set; } = null!;

    /// <summary>Dönem (ETS yılı).</summary>
    public int Period { get; set; }
    /// <summary>Rejim sonucu (t CO₂e veya CO₂).</summary>
    public decimal Total { get; set; }
    /// <summary>Kapsam dayanağı özeti (ör. "denizde ×0,5 + rıhtım ×1").</summary>
    public string ScopeNote { get; set; } = "";
    public DateTime ComputedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Seferin güncel hesabı mı. Sefer düzeltilince yeni hesap yeni kayıt olur, bu kayıt "güncel değil" olur ama silinmez ve değişmez
    /// (YG-044). Toplamlar, raporlar ve listeler yalnız güncel kayıtları kullanır; sefer × rejim için tek güncel kayıt vardır.
    /// </summary>
    public bool IsCurrent { get; set; } = true;
    /// <summary>Kaydın yerini yeni hesaba bıraktığı zaman.</summary>
    public DateTime? SupersededAt { get; set; }
    /// <summary>Hesabın yapıldığı seferin veri sürümü.</summary>
    public int VoyageDataVersion { get; set; } = 1;
}
