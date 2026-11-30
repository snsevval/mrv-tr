namespace MrvTr.Domain.Reporting;

public enum IcbStatus { Valid = 1, Invalid = 2 }

/// <summary>
/// THETIS FuelEU "Initial Compliance Balance in RP revision": doğrulayıcı, FEU raporu Verified as Satisfactory ve
/// VR Satisfactory olduktan sonra ICB belge sürümü üretir (Energy GHG Intensity sekmesindeki değerlerin anlık görüntüsü).
/// FEU raporunda sonradan yapılan her işlem (durum değişikliği / sürüm) mevcut ICB'leri Invalid yapar.
/// Kısmi rapor → Partial ICB (yalnız o kısmi dönem); tam rapor → Full ICB.
/// </summary>
public class InitialComplianceBalance
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReportId { get; set; }
    public int Version { get; set; }
    public bool Partial { get; set; }
    public int Period { get; set; }
    public IcbStatus Status { get; set; } = IcbStatus.Valid;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = "";
    public string EntityName { get; set; } = "";
    public string? Observations { get; set; }

    // Energy GHG Intensity (sol) — rapor hesabının anlık görüntüsü
    public double GhgIntensity { get; set; }
    public double EnergyExclOps { get; set; }
    public double EnergyRfnbo { get; set; }
    public double EnergyOps { get; set; }
    public double EnergySse { get; set; }

    // Sağ taraf (doğrulayıcı düzeltebilir)
    public double Icb { get; set; }
    public double BankedSurplus { get; set; }
    public double AdvanceSurplus { get; set; }
    public int PenaltyYears { get; set; }
    public int NonCompliantPortCalls { get; set; }
}
