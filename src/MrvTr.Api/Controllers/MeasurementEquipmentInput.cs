using System.ComponentModel.DataAnnotations;
using MrvTr.Domain;

namespace MrvTr.Api.Controllers;

public record MeasurementEquipmentInput(
    [Required, StringLength(200)] string Name,
    [StringLength(200)] string? AppliedTo,
    [StringLength(2000)] string? TechnicalDescription)
{
    internal MeasurementEquipment ToEquipment() => new()
    {
        Name = Name.Trim(),
        AppliedTo = AppliedTo?.Trim() ?? "",
        TechnicalDescription = TechnicalDescription?.Trim() ?? "",
    };
}

internal record MeasurementEquipmentItem(Guid Id, string Name, string AppliedTo, string TechnicalDescription)
{
    internal static MeasurementEquipmentItem From(MeasurementEquipment equipment) =>
        new(equipment.Id, equipment.Name, equipment.AppliedTo, equipment.TechnicalDescription);

    internal static (string Name, string AppliedTo, string TechnicalDescription) Key(MeasurementEquipment equipment) =>
        (equipment.Name.ToUpperInvariant(), equipment.AppliedTo.ToUpperInvariant(), equipment.TechnicalDescription.ToUpperInvariant());
}
