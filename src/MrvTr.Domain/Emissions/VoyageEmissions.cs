using MrvTr.Domain.Activity;

namespace MrvTr.Domain.Emissions;

/// <summary>
/// Ortak faaliyet kaydından (Sefer) rejim başına emisyon sonucu üretir (rapor YG-029/045):
/// tek sefer → MRV / ETS / DCS üç ayrı sonuç; sefer ikinci kez girilmez.
/// </summary>
public static class VoyageEmissions
{
    /// <summary>Seferin yakıt satırlarını hesap motoru girdisine çevirir.</summary>
    public static IReadOnlyList<FuelLine> ToLines(Voyage voyage) =>
        voyage.FuelEntries
            .Select(f => new FuelLine(f.FuelKey, f.Mass, f.Machine, f.Category, f.RedII))
            .ToList();

    /// <summary>Tek seferden üç rejim sonucu (ETS yıl/buz parametreli).</summary>
    public static IReadOnlyList<RegimeResult> Compute(Voyage voyage, int etsYear, bool iceClass)
    {
        var lines = ToLines(voyage);
        return
        [
            new RegimeResult("Mrv", EmissionCalculator.MrvTotalCo2e(lines)),       // tüm gazlar, CO₂e
            new RegimeResult("Ets", EmissionCalculator.EtsTotalCo2(lines, etsYear, iceClass)), // kapsam + kademe
            new RegimeResult("Dcs", EmissionCalculator.DcsTotalCo2(lines)),        // yalnız CO₂
        ];
    }
}

/// <summary>Bir rejimin sefer toplam sonucu (ton). Rejim: Mrv/Ets/Dcs.</summary>
public record RegimeResult(string Regime, decimal Total);
