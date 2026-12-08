using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Common;
using MrvTr.Application.Fleet;
using MrvTr.Domain;
using MrvTr.Domain.Emissions;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Emissions;

/// <summary>
/// Durumsuz emisyon hesap ucu (rapor Böl.4). Yakıt satırlarından MRV/ETS/DCS sonucu döner; kayıt tutmaz (what-if hesap makinesi,
/// sefer ve yıllık kayıt formlarının önizlemesi). Hesap, faaliyet tarihinde yürürlükteki rejim profillerinin değerleriyle yapılır —
/// kayıtta yapılan hesapla aynı; ekran kendi katsayılarıyla hesaplamaz. Gerçek kayıt için /api/fleet/.../voyages kullanılır.
/// </summary>
public sealed class EmissionService(MrvTrDbContext db)
{
    /// <param name="Date">Satırın faaliyet tarihi (verilirse o tarihin profili ve ETS yılı; ör. rapor ekranında her seferin kendi tarihi).</param>
    /// <param name="IceClass">Satırın seferi buz sınıfında mı (verilmezse isteğin buz sınıfı).</param>
    public record FuelLineRequest(string FuelKey, decimal Mass, string? Machine, string? Category, bool RedII, DateOnly? Date = null, bool? IceClass = null);
    /// <param name="Date">Faaliyetin tarihi (profil seçimi); verilmezse ETS yılının son günü, o da yoksa bugün.</param>
    public record ComputeRequest(List<FuelLineRequest> Fuels, int EtsYear, bool IceClass, DateOnly? Date = null);

    public sealed record GasView(decimal Co2, decimal Ch4, decimal N2o, decimal Co2e)
    {
        public static GasView From(LineEmission e) => new(e.Co2, e.Ch4, e.N2o, e.Co2e);
    }
    /// <param name="RuleVersions">Satırın hesaplandığı kural sürümleri (satırların tarihleri farklıysa farklı olabilir).</param>
    public sealed record LineResult(GasView Mrv, GasView Ets, decimal Dcs, RuleVersions RuleVersions);
    public sealed record RuleVersions(string Mrv, string Ets, string Dcs)
    {
        public static RuleVersions Of(Dictionary<Regime, RegimeProfile> p) => new(p[Regime.Mrv].RuleVersion, p[Regime.Ets].RuleVersion, p[Regime.Dcs].RuleVersion);
    }
    public sealed record ComputeResult(decimal Mrv, decimal Ets, decimal Dcs, IReadOnlyList<LineResult> Lines, RuleVersions RuleVersions);

    public async Task<Result<ComputeResult>> Compute(ComputeRequest req, CancellationToken token = default)
    {
        if (req.Fuels is null || req.Fuels.Count == 0)
            return Error.BadRequest("At least one fuel line is required.");
        var year = req.EtsYear != 0 ? req.EtsYear : req.Date?.Year ?? TurkeyTime.Today.Year;
        var at = req.Date ?? (req.EtsYear != 0 ? new DateOnly(req.EtsYear, 12, 31) : TurkeyTime.Today);

        var approved = await db.RegimeProfiles.AsNoTracking().Where(p => p.Approved).ToListAsync(token);
        // tarih → üç rejimin profili (satırların tarihleri farklı olabilir)
        var cache = new Dictionary<DateOnly, Dictionary<Regime, RegimeProfile>>();
        Result<Dictionary<Regime, RegimeProfile>> ProfilesAt(DateOnly date)
        {
            if (cache.TryGetValue(date, out var found)) return found;
            var set = new Dictionary<Regime, RegimeProfile>();
            foreach (var regime in new[] { Regime.Mrv, Regime.Ets, Regime.Dcs })
            {
                if (FleetService.RegimeProfileAt(approved, regime, date) is not { } profile) return FleetService.RuleVersionMissing(regime, date);
                set[regime] = profile;
            }
            return cache[date] = set;
        }
        var main = ProfilesAt(at);
        if (!main.IsSuccess) return main.Error!;

        var results = new List<LineResult>();
        decimal mrv = 0, ets = 0, dcs = 0;
        foreach (var f in req.Fuels)
        {
            var profiles = f.Date is { } d ? ProfilesAt(d) : main;
            if (!profiles.IsSuccess) return profiles.Error!;
            var (mrvRules, etsRules, dcsRules) = (profiles.Value[Regime.Mrv].Rules(), profiles.Value[Regime.Ets].Rules(), profiles.Value[Regime.Dcs].Rules());
            if (!mrvRules.Fuels.ContainsKey(f.FuelKey)) return Error.Invalid($"Unknown fuel type: {f.FuelKey}");
            var line = new FuelLine(f.FuelKey, f.Mass, string.IsNullOrWhiteSpace(f.Machine) ? "Not applicable" : f.Machine!,
                string.IsNullOrWhiteSpace(f.Category) ? "EU–EU" : f.Category!, f.RedII);
            var lineYear = f.Date?.Year ?? year;
            var result = new LineResult(
                GasView.From(EmissionCalculator.Mrv(line, mrvRules)),
                GasView.From(EmissionCalculator.EtsBreakdown(EmissionCalculator.Mrv(line, etsRules), line, lineYear, f.IceClass ?? req.IceClass, etsRules)),
                EmissionCalculator.Mrv(line, dcsRules).Co2,
                RuleVersions.Of(profiles.Value));
            results.Add(result);
            mrv += result.Mrv.Co2e;      // tüm gazlar, CO₂e
            ets += result.Ets.Co2e;      // kapsam + kademe + buz
            dcs += result.Dcs;           // yalnız CO₂
        }
        return new ComputeResult(mrv, ets, dcs, results, RuleVersions.Of(main.Value));
    }
}
