namespace MrvTr.Domain.Activity;

public enum VoyageDraftStatus
{
    /// <summary>Taslak: alanlar inceleniyor / tamamlanıyor; hesaba girmez.</summary>
    Taslak,
    /// <summary>Onaylandı: taslaktan sefer ve liman kalışı kayıtları oluştu.</summary>
    Onaylandi,
}

/// <summary>
/// Sefer taslağı: şirketin kendi sisteminden (dış veri bağlantısı) gelen sefer verisi. Her alan kaynağıyla ve durumuyla tutulur;
/// kaynağın boş bıraktığı alan sıfır sayılmaz, "bilinmiyor" olarak bekler. Bütün alanlar bilinince taslak onaylanabilir; onayda
/// ortak sefer kaydı (Voyage) ve varış limanındaki liman kalışı oluşur. Alanı tamamlayan kişi taslağı kendisi onaylayamaz.
/// </summary>
public class VoyageDraft
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ShipId { get; set; }
    public Ship Ship { get; set; } = null!;

    public Guid CompanyId { get; set; }
    public Organization Company { get; set; } = null!;

    /// <summary>Şirketin sefer numarası (ör. V024).</summary>
    public string VoyageNo { get; set; } = "";

    /// <summary>Taslağın geldiği bağlantı (ör. "Company system").</summary>
    public string Connection { get; set; } = "";
    /// <summary>Bağlantı simülasyon (deneme) mu.</summary>
    public bool Simulated { get; set; }
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;

    public VoyageDraftStatus Status { get; set; } = VoyageDraftStatus.Taslak;

    /// <summary>Taslağı en son tamamlayan (bir alanı dolduran) kullanıcı: taslağı onaylayamaz.</summary>
    public string? PreparedByUserId { get; set; }
    public string? PreparedByName { get; set; }
    public string? ApprovedByUserId { get; set; }
    public string? ApprovedByName { get; set; }
    public DateTime? ApprovedAt { get; set; }

    /// <summary>Onayda oluşan sefer ve liman kalışı kayıtları.</summary>
    public Guid? VoyageId { get; set; }
    public Guid? PortStayId { get; set; }

    public List<VoyageDraftField> Fields { get; set; } = [];

    /// <summary>Bütün alanlar biliniyor mu (bilinmeyen alan varken onaylanamaz).</summary>
    public bool IsReady() => Fields.All(f => f.Value is not null);
}

/// <summary>Sefer taslağının bir alanı: değer (null = bilinmiyor), kaynak ve durum.</summary>
public class VoyageDraftField
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid VoyageDraftId { get; set; }
    public VoyageDraft Draft { get; set; } = null!;

    /// <summary>Alan anahtarı: departurePort, departureAt, arrivalPort, arrivalAt, portDepartureAt, distanceNm, seaFuel, berthFuel.</summary>
    public string Key { get; set; } = "";
    public int LineNo { get; set; }

    /// <summary>Değer (metin; tarih "yyyy-MM-ddTHH:mm" UTC, miktar ton). null = bilinmiyor.</summary>
    public string? Value { get; set; }

    /// <summary>Kaynak türü: "system" (bağlantı) ya da "file" (yüklenen dosya).</summary>
    public string Source { get; set; } = "system";
    /// <summary>Kaynağın ayrıntısı: dosya adı ve kullanılan satırlar.</summary>
    public string? SourceDetail { get; set; }

    /// <summary>Durum: "auto" (otomatik kabul), "unknown" (bilinmiyor), "file" (dosyadan tamamlandı).</summary>
    public string Status { get; set; } = "auto";
}
