namespace MrvTr.Domain.Emissions;

public class AnnualEmission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ShipId { get; set; }
    public Ship Ship { get; set; } = null!;
    public Guid CompanyId { get; set; }
    public Organization Company { get; set; } = null!;
    public int Period { get; set; }
    public DateTime RecordedAt { get; set; }
    public string Payload { get; set; } = "";
}
