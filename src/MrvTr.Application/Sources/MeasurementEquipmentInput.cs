using System.ComponentModel.DataAnnotations;
using MrvTr.Domain;

namespace MrvTr.Application.Sources;

public record MeasurementEquipmentInput(
    [Required, StringLength(200)] string Name,
    [StringLength(200)] string? AppliedTo,
    [StringLength(2000)] string? TechnicalDescription)
{
    public MeasurementEquipment ToEquipment() => new()
    {
        Name = Name.Trim(),
        AppliedTo = AppliedTo?.Trim() ?? "",
        TechnicalDescription = TechnicalDescription?.Trim() ?? "",
    };
}

