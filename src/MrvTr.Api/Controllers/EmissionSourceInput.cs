using System.ComponentModel.DataAnnotations;
using MrvTr.Domain;

namespace MrvTr.Api.Controllers;

public record EmissionSourceInput(
    [StringLength(100)] string? Number,
    [Required, StringLength(200)] string Identification,
    [StringLength(200)] string? SourceClass,
    [StringLength(1000)] string? FuelTypes,
    [StringLength(200)] string? MonitoringMethod,
    [StringLength(1000)] string? EquipmentDescription,
    [StringLength(100)] string? Uncertainty,
    [StringLength(2000)] string? TechnicalDescription)
{
    internal EmissionSource ToSource()
    {
        var source = new EmissionSource();
        ApplyTo(source);
        return source;
    }

    internal void ApplyTo(EmissionSource source)
    {
        source.Number = Number?.Trim() ?? "";
        source.Identification = Identification.Trim();
        source.SourceClass = SourceClass?.Trim() ?? "";
        source.FuelTypes = FuelTypes?.Trim() ?? "";
        source.MonitoringMethod = MonitoringMethod?.Trim() ?? "";
        source.EquipmentDescription = EquipmentDescription?.Trim() ?? "";
        source.Uncertainty = Uncertainty?.Trim() ?? "";
        source.TechnicalDescription = TechnicalDescription?.Trim() ?? "";
    }
}

internal record EmissionSourceItem(Guid Id, string Number, string Identification, string SourceClass,
    string FuelTypes, string MonitoringMethod, string EquipmentDescription, string Uncertainty, string TechnicalDescription)
{
    internal static EmissionSourceItem From(EmissionSource source) => new(source.Id, source.Number,
        source.Identification, source.SourceClass, source.FuelTypes, source.MonitoringMethod,
        source.EquipmentDescription, source.Uncertainty, source.TechnicalDescription);

    internal static EmissionSourceItem Key(EmissionSource source) => new(Guid.Empty,
        source.Number.ToUpperInvariant(), source.Identification.ToUpperInvariant(), source.SourceClass.ToUpperInvariant(),
        source.FuelTypes.ToUpperInvariant(), source.MonitoringMethod.ToUpperInvariant(), source.EquipmentDescription.ToUpperInvariant(),
        source.Uncertainty.ToUpperInvariant(), source.TechnicalDescription.ToUpperInvariant());
}
