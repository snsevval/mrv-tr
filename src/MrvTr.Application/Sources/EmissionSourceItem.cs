using MrvTr.Domain;

namespace MrvTr.Application.Sources;

/// <summary>Emisyon kaynağı tablosunun satırı (izleme planı ve emisyon raporu ortak; anlık kopyada da bu biçim saklanır).</summary>
public record EmissionSourceItem(Guid Id, string Number, string Identification, string SourceClass,
    string FuelTypes, string MonitoringMethod, string EquipmentDescription, string Uncertainty, string TechnicalDescription,
    string SourceType, string Name, string IdentificationNumber, decimal? RatingPower, decimal? Sfoc, int? InstallYear,
    string UncertaintyBasis)
{
    public static EmissionSourceItem From(EmissionSource source) => new(source.Id, source.Number,
        source.Identification, source.SourceClass, source.FuelTypes, source.MonitoringMethod,
        source.EquipmentDescription, source.Uncertainty, source.TechnicalDescription,
        source.SourceType, source.Name, source.IdentificationNumber, source.RatingPower, source.Sfoc, source.InstallYear,
        source.UncertaintyBasis);

    public static EmissionSourceItem Key(EmissionSource source) => new(Guid.Empty,
        source.Number.ToUpperInvariant(), source.Identification.ToUpperInvariant(), source.SourceClass.ToUpperInvariant(),
        source.FuelTypes.ToUpperInvariant(), source.MonitoringMethod.ToUpperInvariant(), source.EquipmentDescription.ToUpperInvariant(),
        source.Uncertainty.ToUpperInvariant(), source.TechnicalDescription.ToUpperInvariant(),
        source.SourceType.ToUpperInvariant(), source.Name.ToUpperInvariant(), source.IdentificationNumber.ToUpperInvariant(),
        source.RatingPower, source.Sfoc, source.InstallYear, source.UncertaintyBasis.ToUpperInvariant());
}
