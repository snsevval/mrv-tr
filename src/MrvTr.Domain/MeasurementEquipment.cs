namespace MrvTr.Domain;

public class MeasurementEquipment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? EmissionReportId { get; set; }
    public Guid? MonitoringPlanId { get; set; }
    public string Name { get; set; } = "";
    public string AppliedTo { get; set; } = "";
    public string TechnicalDescription { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
