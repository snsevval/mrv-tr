namespace MrvTr.Domain.Emissions;

/// <summary>
/// Emisyon hesap servisi (rapor Böl.4; AB 2023/2776 Ek I A.1–A.2). Para-benzeri kesinlik için decimal.
/// Faktörler ve formüller raporun "AB MRV Gemi Emisyonu Hesaplama Dosyası" (GHG workbook, GD No.1)
/// EF tablosuna karşı DOĞRULANDI: HFO 3.114 / LNG 2.750 / MDO 3.206 vb. + metan kayması Cj
/// (3.10/1.70/0.20/2.60) + ETS kategori (AB-dışı ×0,5, kapsam-dışı ×0) + kademe (0.40/0.70/1) birebir.
/// Kılavuz örnekleri tutuyor: Örnek 1 (200 t MDO) = 651,02; Örnek 2 (HFO+HVO+LNG) = 2.017,43 t CO₂e.
///
/// MRV: GHG = CO₂ + CH₄·GWP(28) + N₂O·GWP(265); metan kayması yalnız LNG tabanlı yakıtlarda.
/// ETS: RED II biyokütle CO₂ ×0; CH₄/N₂O 2026'dan; kategori (AB-dışı ×0,5, kapsam-dışı ×0);
///      buz sınıfı ×0,95; kademeli giriş 0 (<2024), 0,40(2024)/0,70(2025)/1(≥2026).
/// DCS: yalnız CO₂.
/// </summary>
public static class EmissionCalculator
{
    public const decimal GwpCh4 = 28m;
    public const decimal GwpN2o = 265m;

    /// <summary>
    /// Küresel ısınma potansiyelleri — hesabın dayandığı rejim profilinden gelir (RegimeProfile.GwpCh4 / GwpN2o).
    /// Profil sürümü değişince geçmiş hesaplar kendi profilinin değerleriyle kalır.
    /// </summary>
    public sealed record Gwp(decimal Ch4, decimal N2o)
    {
        /// <summary>IPCC AR5 (100 yıl): CH₄ 28, N₂O 265 — tohum profillerin değerleri.</summary>
        public static readonly Gwp Ar5 = new(GwpCh4, GwpN2o);
    }

    /// <summary>Tank-to-Wake emisyon faktörleri (AB 2023/2776 Ek I A.2). methane = metan kayması uygulanır.</summary>
    public static readonly IReadOnlyDictionary<string, FuelFactor> Factors = new Dictionary<string, FuelFactor>
    {
        ["HFO"] = new("HFO (ISO 8217 RME–RMK)", 3.114m, 0.00005m, 0.00018m, false),
        ["LFO"] = new("LFO (ISO 8217 RMA–RMD)", 3.151m, 0.00005m, 0.00018m, false),
        ["MDO"] = new("MDO/MGO (ISO 8217 DMX–DMB)", 3.206m, 0.00005m, 0.00018m, false),
        ["LNG"] = new("LNG", 2.750m, 0m, 0.00011m, true),
        ["LPGb"] = new("LPG (Butane)", 3.030m, 0.00005m, 0.00018m, false),
        ["LPGp"] = new("LPG (Propane)", 3.000m, 0.00005m, 0.00018m, false),
        ["Methanol"] = new("Methanol (fossil)", 1.375m, 0.00005m, 0.00018m, false),
        ["HVO"] = new("HVO", 3.115m, 0.00005m, 0.00018m, false),
        ["BioLNG"] = new("Bio-LNG", 2.750m, 0m, 0.00018m, true),  // rapor EF tablosu: N2O 0.00018 (LNG'den farklı)
        ["Biodiesel"] = new("Biodiesel", 2.834m, 0.00005m, 0.00018m, false),
        ["eLNG"] = new("e-LNG", 2.750m, 0m, 0.00018m, true),      // rapor EF tablosu: N2O 0.00018
        ["ediesel"] = new("e-diesel", 3.206m, 0.00005m, 0.00018m, false),
    };

    /// <summary>Metan kayması Cj (yakıt kütlesinin %'si, %50 yükte) — yalnız metan tabanlı yakıtlar için.</summary>
    public static readonly IReadOnlyDictionary<string, decimal> MachineSlip = new Dictionary<string, decimal>
    {
        ["Not applicable"] = 0m,
        ["LNG Otto (dual-fuel, medium-speed)"] = 3.1m,
        ["LNG Otto (dual-fuel, slow-speed)"] = 1.7m,
        ["LNG Diesel (dual-fuel, slow-speed)"] = 0.2m,
        ["LBSI"] = 2.6m,
    };

    /// <summary>Sefer kategorisi coğrafi kapsam çarpanı (ETS).</summary>
    public static readonly IReadOnlyDictionary<string, decimal> CategoryFactor = new Dictionary<string, decimal>
    {
        ["EU–EU"] = 1m,
        ["EU→non-EU"] = 0.5m,
        ["non-EU→EU"] = 0.5m,
        ["Within port"] = 1m,
        ["Out of scope"] = 0m,
    };

    /// <summary>Bir yakıt satırı için MRV emisyonları (AB 2023/2776 Ek I A.1).</summary>
    public static LineEmission Mrv(FuelLine line) => Mrv(line, Gwp.Ar5);

    public static LineEmission Mrv(FuelLine line, Gwp gwp)
    {
        var ef = Factors[line.FuelKey];
        var cj = ef.Methane && MachineSlip.TryGetValue(line.Machine, out var slip) ? slip : 0m;
        var m = line.Mass;
        var mNC = m * cj / 100m;              // kaçan (yanmamış) kütle — CH₄ kayması kaynağı
        var co2 = (m - mNC) * ef.Co2;
        var ch4 = (m - mNC) * ef.Ch4 + mNC;   // + CH₄_S (= M_i,NC)
        var n2o = (m - mNC) * ef.N2o;
        var co2e = co2 + ch4 * gwp.Ch4 + n2o * gwp.N2o;
        return new LineEmission(co2, ch4, n2o, co2e);
    }

    /// <summary>Bir yakıt satırı için ETS kapsamındaki emisyon (adım 1.1–1.7).</summary>
    public static decimal Ets(LineEmission em, FuelLine line, int year, bool ice) =>
        EtsBreakdown(em, line, year, ice).Co2e;

    /// <summary>ETS kapsamı ve dönem çarpanları uygulandıktan sonra gaz bazında miktarlar.</summary>
    public static LineEmission EtsBreakdown(LineEmission em, FuelLine line, int year, bool ice) => EtsBreakdown(em, line, year, ice, Gwp.Ar5);

    public static LineEmission EtsBreakdown(LineEmission em, FuelLine line, int year, bool ice, Gwp gwp)
    {
        var co2 = line.RedII ? 0m : em.Co2;
        var ch4 = year >= 2026 ? em.Ch4 : 0m;
        var n2o = year >= 2026 ? em.N2o : 0m;
        var phase = year < 2024 ? 0m : year == 2024 ? 0.40m : year == 2025 ? 0.70m : 1m;   // B12: denizcilik ETS 2024te başladı (öncesi 0)
        var cat = CategoryFactor.TryGetValue(line.Category, out var c) ? c : 1m;
        decimal Scale(decimal amount) => amount * cat * (ice ? 0.95m : 1m) * phase;
        return new LineEmission(Scale(co2), Scale(ch4), Scale(n2o), Scale(co2 + (ch4 * gwp.Ch4 + n2o * gwp.N2o)));
    }

    // --- Toplamlar (rejim profiline göre) ---
    public static decimal MrvTotalCo2e(IEnumerable<FuelLine> lines) => MrvTotalCo2e(lines, Gwp.Ar5);
    public static decimal MrvTotalCo2e(IEnumerable<FuelLine> lines, Gwp gwp) => lines.Sum(l => Mrv(l, gwp).Co2e);
    public static decimal EtsTotalCo2(IEnumerable<FuelLine> lines, int year, bool ice) => EtsTotalCo2(lines, year, ice, Gwp.Ar5);
    public static decimal EtsTotalCo2(IEnumerable<FuelLine> lines, int year, bool ice, Gwp gwp) =>
        lines.Sum(l => EtsBreakdown(Mrv(l, gwp), l, year, ice, gwp).Co2e);
    public static decimal DcsTotalCo2(IEnumerable<FuelLine> lines) => lines.Sum(l => Mrv(l).Co2); // DCS: yalnız CO₂
}

/// <summary>Bir yakıt için uygulanan emisyon faktörleri (t emisyon / t yakıt).</summary>
public record FuelFactor(string Label, decimal Co2, decimal Ch4, decimal N2o, bool Methane);

/// <summary>Bir hesap girdisi: yakıt türü, kütle (t), makine (metan kayması için), sefer kategorisi, RED II biyokütle.</summary>
public record FuelLine(string FuelKey, decimal Mass, string Machine = "Not applicable", string Category = "EU–EU", bool RedII = false);

/// <summary>Bir satırın emisyon sonucu (ton).</summary>
public record LineEmission(decimal Co2, decimal Ch4, decimal N2o, decimal Co2e);
