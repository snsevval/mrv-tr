namespace MrvTr.Domain;

public class EmissionSource
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? EmissionReportId { get; set; }
    public Guid? MonitoringPlanId { get; set; }
    public string Number { get; set; } = "";
    public string Identification { get; set; } = "";
    public string SourceClass { get; set; } = "";
    public string FuelTypes { get; set; } = "";
    public string MonitoringMethod { get; set; } = "";
    public string EquipmentDescription { get; set; } = "";
    public string Uncertainty { get; set; } = "";
    public string TechnicalDescription { get; set; } = "";
    // THETIS "CO₂ emission source" penceresi
    public string SourceType { get; set; } = "";
    public string Name { get; set; } = "";
    public string IdentificationNumber { get; set; } = "";
    public decimal? RatingPower { get; set; }
    public decimal? Sfoc { get; set; }
    public int? InstallYear { get; set; }
    public string UncertaintyBasis { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Plan → rapor / MRV → FEU kopyası (tüm alanlar, yeni kimlik)
    public EmissionSource CopyFor(Guid? planId, Guid? reportId, DateTime createdAt)
    {
        var copy = (EmissionSource)MemberwiseClone();
        copy.Id = Guid.NewGuid();
        copy.MonitoringPlanId = planId;
        copy.EmissionReportId = reportId;
        copy.CreatedAt = createdAt;
        return copy;
    }
}
