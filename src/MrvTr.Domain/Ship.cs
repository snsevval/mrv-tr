namespace MrvTr.Domain;

/// <summary>
/// Gemi (rapor Şekil 23, YG-011). IMO numarasıyla benzersizdir.
/// Zamanlı gemi özellikleri (tonaj, bayrak değişimi vb.) sonraki milestone'da ayrı varlık olur.
/// </summary>
public class Ship
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Imo { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? ShipType { get; set; }

    public string? Flag { get; set; }

    /// <summary>
    /// THETIS "Ship" penceresi (Ship Particulars + Owner): port of registry, home port, classification society, gross tonnage,
    /// deadweight, ice class, technical efficiency, other characteristics ve gemi sahibi — JSON olarak.
    /// Name / ShipType / Flag ayrı sütunlarda tutulur.
    /// </summary>
    public string? ParticularsJson { get; set; }
}
