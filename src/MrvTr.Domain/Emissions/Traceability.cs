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
    public bool Approved { get; set; }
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
}
