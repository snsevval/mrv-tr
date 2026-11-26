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
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
