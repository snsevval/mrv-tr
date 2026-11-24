using MrvTr.Domain.Activity;
using MrvTr.Domain.Emissions;

namespace MrvTr.Tests;

/// <summary>
/// M3 kabul (rapor YG-029): ORTAK faaliyet kaydı birden çok rejimde kullanılır —
/// tek sefer → MRV/ETS/DCS üç ayrı sonuç; sefer ikinci kez girilmez (Tablo 4).
/// </summary>
public class VoyageEmissionsTests
{
    [Fact]
    public void Single_voyage_yields_three_regime_results_matching_table4()
    {
        // Rapor Tablo 4: Santos→Rotterdam. TEK sefer, üç yakıt satırı:
        var voyage = new Voyage
        {
            DeparturePort = "BRSSZ",
            ArrivalPort = "NLRTM",
            FuelEntries =
            [
                new FuelEntry { FuelKey = "HFO", Mass = 520m, Category = "non-EU→EU" }, // denizde
                new FuelEntry { FuelKey = "MDO", Mass = 12m, Category = "non-EU→EU" },  // denizde
                new FuelEntry { FuelKey = "MDO", Mass = 9m, Category = "Within port" }, // rıhtım
            ],
        };

        var results = VoyageEmissions.Compute(voyage, etsYear: 2026, iceClass: false);

        decimal R(string regime) => Math.Round(results.Single(x => x.Regime == regime).Total, 2);
        Assert.Equal(1713.17m, R("Mrv")); // AB MRV, tüm gazlar
        Assert.Equal(871.23m, R("Ets"));  // AB ETS, denizde ×0,5 + rıhtım ×1
        Assert.Equal(1686.61m, R("Dcs"));  // IMO DCS, yalnız CO₂

        // Tek faaliyet kaydından üç sonuç; sefer tek kez
        Assert.Equal(3, results.Count);
        Assert.Equal(3, voyage.FuelEntries.Count);
    }
}
