using MrvTr.Domain.Emissions;

namespace MrvTr.Tests;

/// <summary>
/// M3 hesap çekirdeği (rapor Böl.4). Prototipin doğrulanmış değerlerine karşı:
/// GD No.1 §4.7 Örnek 2 → MRV toplam 2.017,43 t CO₂e.
/// </summary>
public class EmissionCalculatorTests
{
    // GD No.1 §4.7 Örnek 2: HFO 100 + HVO 200 + LNG 300 (LNG Otto medium-speed), hepsi EU–EU
    private static FuelLine[] Example2() =>
    [
        new("HFO", 100m),
        new("HVO", 200m),
        new("LNG", 300m, "LNG Otto (dual-fuel, medium-speed)"),
    ];

    [Fact]
    public void Example1_200t_MDO_is_651_02()
    {
        // Rapor GHG workbook / GD No.1 §4.7 Örnek 1: 200 t MDO → 641,2 + 0,28 + 9,54 = 651,02
        var e = EmissionCalculator.Mrv(new FuelLine("MDO", 200m));
        Assert.Equal(641.20m, Math.Round(e.Co2, 2));
        Assert.Equal(651.02m, Math.Round(e.Co2e, 2));
    }

    [Fact]
    public void Example2_MRV_total_is_2017_43()
    {
        var total = EmissionCalculator.MrvTotalCo2e(Example2());
        Assert.Equal(2017.43m, Math.Round(total, 2));
    }

    [Fact]
    public void HFO_single_line_matches_reference()
    {
        var e = EmissionCalculator.Mrv(new FuelLine("HFO", 100m));
        Assert.Equal(311.40m, Math.Round(e.Co2, 2));
        Assert.Equal(316.31m, Math.Round(e.Co2e, 2)); // 311.4 + 0.005·28 + 0.018·265
    }

    [Fact]
    public void LNG_applies_methane_slip_only_to_methane_fuels()
    {
        // LNG, medium-speed slip = %3.1 → 9.3 t yanmamış kütle CH₄'e kayar
        var l = EmissionCalculator.Mrv(new FuelLine("LNG", 300m, "LNG Otto (dual-fuel, medium-speed)"));
        Assert.Equal(799.425m, Math.Round(l.Co2, 3)); // (300-9.3)·2.750
        Assert.Equal(9.300m, Math.Round(l.Ch4, 3));

        // 'Not applicable' makinede kayma yok
        var noSlip = EmissionCalculator.Mrv(new FuelLine("LNG", 300m));
        Assert.Equal(825.000m, Math.Round(noSlip.Co2, 3)); // 300·2.750
    }

    [Fact]
    public void DCS_counts_only_CO2()
    {
        // 311.4 + 623.0 + 799.425
        Assert.Equal(1733.825m, Math.Round(EmissionCalculator.DcsTotalCo2(Example2()), 3));
    }

    [Fact]
    public void ETS_phase_in_and_pre2026_excludes_CH4_N2O()
    {
        var line = new FuelLine("HFO", 100m);
        var em = EmissionCalculator.Mrv(line);
        // 2024: yalnız CO₂ (CH₄/N₂O 2026'dan) × kademe 0.40 → 311.4·0.40
        Assert.Equal(124.56m, Math.Round(EmissionCalculator.Ets(em, line, 2024, false), 2));
        // 2026: CH₄/N₂O dahil × kademe 1 → 316.31
        Assert.Equal(316.31m, Math.Round(EmissionCalculator.Ets(em, line, 2026, false), 2));
        // 2025 kademe 0.70
        Assert.Equal(217.98m, Math.Round(EmissionCalculator.Ets(em, line, 2025, false), 2)); // 311.4·0.70
    }

    [Fact]
    public void ETS_scope_factors_and_ice_class()
    {
        var em = EmissionCalculator.Mrv(new FuelLine("HFO", 100m));
        // Kapsam dışı sefer → 0
        Assert.Equal(0m, EmissionCalculator.Ets(em, new FuelLine("HFO", 100m, Category: "Out of scope"), 2026, false));
        // AB-dışı sefer ×0.5
        Assert.Equal(158.16m, Math.Round(EmissionCalculator.Ets(em, new FuelLine("HFO", 100m, Category: "EU→non-EU"), 2026, false), 2)); // 316.31·0.5
        // Buz sınıfı ×0.95
        Assert.Equal(300.49m, Math.Round(EmissionCalculator.Ets(em, new FuelLine("HFO", 100m), 2026, true), 2)); // 316.31·0.95
    }
}
