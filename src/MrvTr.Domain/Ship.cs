namespace MrvTr.Domain;

/// <summary>
/// Gemi (rapor Şekil 23, YG-011). IMO numarasıyla benzersizdir.
/// Zamanlı gemi özellikleri (tonaj, bayrak değişimi vb.) sonraki milestone'da ayrı varlık olur.
/// </summary>
/// <remarks>
/// THETIS "Ship" penceresi (Ship Particulars + Owner) ayrı sütunlarda tutulur (KK-011): tonaj ve buz sınıfı gibi değerler
/// kapsam ve yoğunluk hesaplarında sorgulanabilir, sunucu da doğrulayabilir. Eskiden tek bir JSON metniydi.
/// </remarks>
public class Ship
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Imo { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? ShipType { get; set; }

    public string? Flag { get; set; }

    // --- Ship Particulars ---
    public string? PortOfRegistry { get; set; }
    public string? HomePort { get; set; }
    /// <summary>PSC gemi tipi (gemi tipinden türetilir; arayüzün kaydettiği hali saklanır).</summary>
    public string? PscShipType { get; set; }
    public string? ClassificationSociety { get; set; }
    /// <summary>Gros tonaj (GT).</summary>
    public decimal? GrossTonnage { get; set; }
    /// <summary>Dedveyt (ton).</summary>
    public decimal? Deadweight { get; set; }
    public string? IceClass { get; set; }
    /// <summary>Teknik verimlilik türü: EIV, EEDI veya EEXI.</summary>
    public string? TechnicalEfficiencyType { get; set; }
    /// <summary>Teknik verimlilik değeri (gCO₂/t·nm).</summary>
    public decimal? TechnicalEfficiencyValue { get; set; }
    public string? OtherCharacteristics { get; set; }

    // --- Owner (gemi sahibi) ---
    public string? OwnerNumber { get; set; }
    public string? OwnerName { get; set; }
    public string? OwnerTaxNumber { get; set; }
    public string? OwnerContactPerson { get; set; }
    public string? OwnerEmail { get; set; }
    public string? OwnerPhone { get; set; }
    public string? OwnerAddress { get; set; }
    public string? OwnerCity { get; set; }
    public string? OwnerCountry { get; set; }
    public string? OwnerPrincipalPlaceOfBusiness { get; set; }
}
