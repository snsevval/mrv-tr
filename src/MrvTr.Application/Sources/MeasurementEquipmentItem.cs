using MrvTr.Domain;

namespace MrvTr.Application.Sources;

/// <summary>Ölçüm ekipmanı tablosunun satırı (izleme planı ve emisyon raporu ortak).</summary>
public record MeasurementEquipmentItem(Guid Id, string Name, string AppliedTo, string TechnicalDescription)
{
    public static MeasurementEquipmentItem From(MeasurementEquipment equipment) =>
        new(equipment.Id, equipment.Name, equipment.AppliedTo, equipment.TechnicalDescription);

    public static (string Name, string AppliedTo, string TechnicalDescription) Key(MeasurementEquipment equipment) =>
        (equipment.Name.ToUpperInvariant(), equipment.AppliedTo.ToUpperInvariant(), equipment.TechnicalDescription.ToUpperInvariant());
}
