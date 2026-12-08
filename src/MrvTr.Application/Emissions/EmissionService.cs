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
    public record FuelLineRequest(string FuelKey, decimal Mass, string? Machine, string? Category, bool RedII);
    /// <param name="Date">Faaliyetin tarihi (profil seçimi); verilmezse ETS yılının son günü, o da yoksa bugün.</param>
    public record ComputeRequest(List<FuelLineRequest> Fuels, int EtsYear, bool IceClass, DateOnly? Date = null);

    public sealed record GasView(decimal Co2, decimal Ch4, decimal N2o, decimal Co2e)
    {
        public static GasView From(LineEmission e) => new(e.Co2, e.Ch4, e.N2o, e.Co2e);
    }
    public sealed record LineResult(GasView Mrv, GasView Ets, decimal Dcs);
    public sealed record RuleVersions(string Mrv, string Ets, string Dcs);
    public sealed record ComputeResult(decimal Mrv, decimal Ets, decimal Dcs, IReadOnlyList<LineResult> Lines, RuleVersions RuleVersions);

    public async Task<Result<ComputeResult>> Compute(ComputeRequest req, CancellationToken token = default)
    {
        if (req.Fuels is null || req.Fuels.Count == 0)
            return Error.BadRequest("At least one fuel line is required.");
        var year = req.EtsYear != 0 ? req.EtsYear : req.Date?.Year ?? TurkeyTime.Today.Year;
        var at = req.Date ?? (req.EtsYear != 0 ? new DateOnly(req.EtsYear, 12, 31) : TurkeyTime.Today);

        var approved = await db.RegimeProfiles.AsNoTracking().Where(p => p.Approved).ToListAsync(token);
        var profiles = new Dictionary<Regime, RegimeProfile>();
        foreach (var regime in new[] { Regime.Mrv, Regime.Ets, Regime.Dcs })
        {
            if (FleetService.RegimeProfileAt(approved, regime, at) is not { } profile) return FleetService.RuleVersionMissing(regime, at);
            profiles[regime] = profile;
        }
        var (mrvRules, etsRules, dcsRules) = (profiles[Regime.Mrv].Rules(), profiles[Regime.Ets].Rules(), profiles[Regime.Dcs].Rules());

        foreach (var f in req.Fuels)
            if (!mrvRules.Fuels.ContainsKey(f.FuelKey))
                return Error.Invalid($"Unknown fuel type: {f.FuelKey}");

        var lines = req.Fuels.Select(f => new FuelLine(
            f.FuelKey, f.Mass,
            string.IsNullOrWhiteSpace(f.Machine) ? "Not applicable" : f.Machine!,
            string.IsNullOrWhiteSpace(f.Category) ? "EU–EU" : f.Category!,
            f.RedII)).ToList();

        var results = lines.Select(l => new LineResult(
            GasView.From(EmissionCalculator.Mrv(l, mrvRules)),
            GasView.From(EmissionCalculator.EtsBreakdown(EmissionCalculator.Mrv(l, etsRules), l, year, req.IceClass, etsRules)),
            EmissionCalculator.Mrv(l, dcsRules).Co2)).ToList();
        return new ComputeResult(
            EmissionCalculator.MrvTotalCo2e(lines, mrvRules),                     // tüm gazlar, CO₂e
            EmissionCalculator.EtsTotalCo2(lines, year, req.IceClass, etsRules),  // kapsam + kademe + buz
            EmissionCalculator.DcsTotalCo2(lines, dcsRules),                      // yalnız CO₂
            results,
            new RuleVersions(profiles[Regime.Mrv].RuleVersion, profiles[Regime.Ets].RuleVersion, profiles[Regime.Dcs].RuleVersion));
    }
}
