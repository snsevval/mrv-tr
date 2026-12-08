using System.Text.Json;
using System.Text.Json.Serialization;

namespace MrvTr.Domain.Emissions;

/// <summary>
/// Bir rejim profilinin hesap parametreleri (rapor Ek A.5.2; YG-081/082): yakıt emisyon faktörleri (CO₂, CH₄, N₂O; metan tabanlı mı),
/// makineye göre metan kayması, kapsam kategorisinin oranı (ör. AB dışından AB'ye ×0,5), ETS'nin yıllara göre geçiş oranları,
/// CH₄ / N₂O'nun ETS'ye girdiği yıl, buz sınıfı indirimi ve GWP. Formül kodda kalır (<see cref="EmissionCalculator"/>), değerler
/// profilde; profil değişince kod değişmez. <see cref="Default"/>: bugünkü mevzuat değerleri (v1 profilleri).
/// </summary>
public sealed record EmissionRules(
    IReadOnlyDictionary<string, FuelFactor> Fuels,
    IReadOnlyDictionary<string, decimal> MethaneSlip,
    IReadOnlyDictionary<string, decimal> Coverage,
    IReadOnlyDictionary<int, decimal> PhaseIn,
    int NonCo2FromYear,
    decimal IceFactor,
    EmissionCalculator.Gwp Gwp)
{
    /// <summary>Bugünkü mevzuat değerleri: AB 2023/2776 Ek I A.2 faktörleri, ETS 2024 %40 / 2025 %70 / 2026+ %100, CH₄–N₂O 2026'dan, buz ×0,95, AR5.</summary>
    public static EmissionRules Default { get; } = new(
        EmissionCalculator.Factors, EmissionCalculator.MachineSlip, EmissionCalculator.CategoryFactor,
        new Dictionary<int, decimal> { [2024] = 0.40m, [2025] = 0.70m, [2026] = 1m }, 2026, 0.95m, EmissionCalculator.Gwp.Ar5);

    /// <summary>Yılın ETS geçiş oranı: o yıla kadarki son tanım; ilk tanımdan önceki yıllarda 0 (denizcilik ETS'si 2024'te başladı).</summary>
    public decimal Phase(int year)
    {
        var applicable = PhaseIn.Where(p => p.Key <= year).OrderBy(p => p.Key).ToList();
        return applicable.Count == 0 ? 0m : applicable[^1].Value;
    }

    /// <summary>Kategorinin kapsam oranı (tanımsız kategori ×1 — eski davranış).</summary>
    public decimal CoverageOf(string category) => Coverage.TryGetValue(category, out var c) ? c : 1m;

    public EmissionRules WithGwp(EmissionCalculator.Gwp gwp) => this with { Gwp = gwp };

    // ---- profilde saklanan biçim (JSON); GWP profilin kendi sütunlarında ----

    /// <summary>Profilde saklanan parametreler (GWP hariç).</summary>
    public sealed class Parameters
    {
        public Dictionary<string, FuelParameter> Fuels { get; set; } = [];
        public Dictionary<string, decimal> MethaneSlip { get; set; } = [];
        public Dictionary<string, decimal> Coverage { get; set; } = [];
        public Dictionary<string, decimal> PhaseIn { get; set; } = [];
        public int NonCo2FromYear { get; set; }
        public decimal IceFactor { get; set; }
    }

    public sealed class FuelParameter
    {
        public string Label { get; set; } = "";
        public decimal Co2 { get; set; }
        public decimal Ch4 { get; set; }
        public decimal N2o { get; set; }
        public bool Methane { get; set; }
    }

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = false, NumberHandling = JsonNumberHandling.Strict };

    public Parameters ToParameters() => new()
    {
        Fuels = Fuels.ToDictionary(f => f.Key, f => new FuelParameter { Label = f.Value.Label, Co2 = f.Value.Co2, Ch4 = f.Value.Ch4, N2o = f.Value.N2o, Methane = f.Value.Methane }),
        MethaneSlip = MethaneSlip.ToDictionary(), Coverage = Coverage.ToDictionary(),
        PhaseIn = PhaseIn.ToDictionary(p => p.Key.ToString(System.Globalization.CultureInfo.InvariantCulture), p => p.Value),
        NonCo2FromYear = NonCo2FromYear, IceFactor = IceFactor,
    };

    public string ToJson() => JsonSerializer.Serialize(ToParameters(), Json);

    public static EmissionRules From(Parameters p, EmissionCalculator.Gwp gwp) => new(
        p.Fuels.ToDictionary(f => f.Key, f => new FuelFactor(f.Value.Label, f.Value.Co2, f.Value.Ch4, f.Value.N2o, f.Value.Methane)),
        p.MethaneSlip, p.Coverage,
        p.PhaseIn.ToDictionary(x => int.Parse(x.Key, System.Globalization.CultureInfo.InvariantCulture), x => x.Value),
        p.NonCo2FromYear, p.IceFactor, gwp);

    public static EmissionRules FromJson(string json, EmissionCalculator.Gwp gwp) =>
        From(JsonSerializer.Deserialize<Parameters>(json, Json) ?? throw new InvalidOperationException("Empty regime profile parameters."), gwp);
}
