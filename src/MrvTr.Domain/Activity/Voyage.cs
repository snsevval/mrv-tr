namespace MrvTr.Domain.Activity;

/// <summary>
/// Sefer — ORTAK FAALİYET KAYDI (rapor Böl.16.6, Şekil 24, YG-028/029). Rejimden BAĞIMSIZ:
/// bir kez girilir, her rejim (MRV/ETS/DCS) kendi kapsam değerlendirmesini ve hesabını buna bağlar.
/// Gemi × liman çifti × tarih. Yakıt satırları (FuelEntry) bu sefere aittir.
/// </summary>
public class Voyage
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ShipId { get; set; }
    public Ship Ship { get; set; } = null!;

    /// <summary>Seferi kaydeden/sorumlu şirket (sorumluluk dönemi sahibi).</summary>
    public Guid CompanyId { get; set; }
    public Organization Company { get; set; } = null!;

    /// <summary>Şirketin sefer numarası (ör. V024) — opsiyonel; sefer taslağından gelen kayıtta dolu.</summary>
    public string? VoyageNo { get; set; }

    public string DeparturePort { get; set; } = "";   // ör. BRSSZ (Santos)
    public string ArrivalPort { get; set; } = "";      // ör. NLRTM (Rotterdam)
    public DateOnly DepartureDate { get; set; }
    public DateOnly ArrivalDate { get; set; }
    /// <summary>Kalkış saati (ATD, "HH:mm") — opsiyonel.</summary>
    public string? DepartureTime { get; set; }
    /// <summary>Varış saati (ATA, "HH:mm") — opsiyonel.</summary>
    public string? ArrivalTime { get; set; }

    public string? PortActivity { get; set; }
    public string? PortCountry { get; set; }

    public decimal? DistanceNm { get; set; }
    public decimal? SeaHours { get; set; }

    /// <summary>
    /// Veri sürümü (rapor YG-036): her düzeltmede bir artar. Önceki sürümün değerleri, düzeltmeyi yapan ve gerekçe denetim izinde;
    /// önceki sürümle yapılmış hesaplar kendi girdi anlık görüntüleriyle değişmeden kalır (güncel değil olarak).
    /// </summary>
    public int DataVersion { get; set; } = 1;
    /// <summary>Son düzeltmenin zamanı (yıllık kayıt ve rapor "sonradan değişti" denetimi bununla).</summary>
    public DateTime? UpdatedAt { get; set; }
    /// <summary>Son düzeltmenin gerekçesi (önceki gerekçeler denetim izinde).</summary>
    public string? ChangeReason { get; set; }

    public List<FuelEntry> FuelEntries { get; set; } = [];

    /// <summary>Bütün yakıt miktarları biliniyor mu. Bilinmeyen miktarı olan sefer kaydedilir ama hesaplanmaz; dönemin raporu gönderilemez.</summary>
    public bool IsComplete() => FuelEntries.All(f => f.Mass is not null);
}

/// <summary>
/// Sefer yakıt satırı (rapor Ek-E "Yakıt tüketimi"): hangi yakıttan kaç ton, hangi makinede
/// (metan kayması için), hangi coğrafi kapsam ayağında. Kapsam ETS hesabında ×0,5 / ×1 belirler.
/// </summary>
public class FuelEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid VoyageId { get; set; }
    public Voyage Voyage { get; set; } = null!;

    /// <summary>EmissionCalculator.Factors anahtarı: HFO, LFO, MDO, LNG, HVO, …</summary>
    public string FuelKey { get; set; } = "";

    /// <summary>
    /// Kütle (ton). <c>null</c> = henüz bilinmiyor (ör. yakıt teslim belgesi bekleniyor) — sefer eksik sayılır, hesaplanmaz;
    /// <c>0</c> = ölçülmüş sıfır (yakıt türü vardı ama tüketilmedi) — geçerli değer, hesaba sıfır katkı.
    /// </summary>
    public decimal? Mass { get; set; }

    /// <summary>Metan kayması makinesi (yalnız LNG tabanlı): 'Not applicable' vb.</summary>
    public string Machine { get; set; } = "Not applicable";

    /// <summary>Coğrafi kapsam ayağı (ETS çarpanı): EU–EU, non-EU→EU, EU→non-EU, Within port, Out of scope.</summary>
    public string Category { get; set; } = "EU–EU";

    /// <summary>Liman faaliyeti. Liman kayıtlarında her yakıt satırı farklı bir faaliyete ait olabilir.</summary>
    public string? PortActivity { get; set; }

    /// <summary>RED II sürdürülebilir biyokütle → ETS CO₂'si 0 sayılır.</summary>
    public bool RedII { get; set; }

    /// <summary>Satırın seferdeki sırası (girildiği sıra; düzeltme formu aynı sırayla açılır).</summary>
    public int LineNo { get; set; }
}
