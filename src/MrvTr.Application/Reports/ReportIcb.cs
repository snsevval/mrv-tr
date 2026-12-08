using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Common;
using MrvTr.Domain;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Reports;

public sealed record IcbInputs(double? Icb, double BankedSurplus, double AdvanceSurplus, int PenaltyYears, int NonCompliantPortCalls);

public sealed record IcbGenerateRequest(double GhgIntensity, double EnergyExclOps, double EnergyRfnbo, double EnergyOps, double EnergySse,
    double Icb, double BankedSurplus, double AdvanceSurplus, int PenaltyYears, int NonCompliantPortCalls, string? Observations);

public sealed record IcbView(Guid Id, Guid ReportId, int Version, bool Partial, int Period, string Status, DateTime CreatedAt, string CreatedBy,
    string EntityName, string? Observations, double GhgIntensity, double EnergyExclOps, double EnergyRfnbo, double EnergyOps, double EnergySse,
    double Icb, double BankedSurplus, double AdvanceSurplus, int PenaltyYears, int NonCompliantPortCalls)
{
    public static IcbView From(InitialComplianceBalance i) => new(i.Id, i.ReportId, i.Version, i.Partial, i.Period, i.Status.ToString(),
        i.CreatedAt, i.CreatedBy, i.EntityName, i.Observations, i.GhgIntensity, i.EnergyExclOps, i.EnergyRfnbo, i.EnergyOps, i.EnergySse,
        i.Icb, i.BankedSurplus, i.AdvanceSurplus, i.PenaltyYears, i.NonCompliantPortCalls);
}

public sealed record IcbOverview(bool CanEdit, bool CanGenerate, bool Partial, IcbInputs? Inputs, IEnumerable<IcbView> Versions);

public sealed record IcbInputsSaved(IcbInputs Inputs);

/// <summary>
/// THETIS FuelEU "Energy GHG Intensity": düzeltilebilir değerler (ICB, Banked surplus, Advance surplus, cezalı ardışık yıl
/// sayısı, uyumsuz liman uğrağı sayısı) ve "Generate Initial Compliance Balance document version" — atanmış, akredite doğrulayıcı.
/// </summary>
public sealed class ReportIcb(MrvTrDbContext db, ReportAccess access)
{
    private static readonly JsonSerializerOptions IcbJson = new(JsonSerializerDefaults.Web);

    /// <summary>FuelEU GHG yoğunluğu hedefi (gCO2eq/MJ): 91,16 referansından dönemin azaltım oranı kadar düşük.</summary>
    public static double FeuTarget(int year) => 91.16 * (1 - (year >= 2050 ? 0.8 : year >= 2045 ? 0.62 : year >= 2040 ? 0.31
        : year >= 2035 ? 0.145 : year >= 2030 ? 0.06 : 0.02));

    /// <summary>B23: ICB sunucuda hesaplanır = (hedef − gerçek yoğunluk) × toplam enerji / 1000 [t CO2eq].</summary>
    public static double ComputeIcb(int period, double ghgIntensity, double energyExclOps, double energyOps) =>
        Math.Round((FeuTarget(period) - ghgIntensity) * (energyExclOps + energyOps) / 1000, 2);

    private async Task<bool> CanVerifierGenerateIcb(EmissionReport report, Organization org) =>
        org.Type == OrganizationType.Dogrulayici && report.Regime == Regime.FuelEu
        && await access.ReportVerifierAccredited(report, org.Id);

    public async Task<Result<IcbOverview>> GetAsync(Actor actor, Guid id)
    {
        var org = actor.Organization;
        var report = await access.Visible(db.EmissionReports, actor).FirstOrDefaultAsync(r => r.Id == id);
        if (report is null || report.Regime != Regime.FuelEu || org.Type is not (OrganizationType.Sirket or OrganizationType.Dogrulayici))
            return Error.NotFound();
        var canEdit = await CanVerifierGenerateIcb(report, org);
        var vrSatisfactory = await db.VerificationReports.AnyAsync(v => v.ReportId == id && v.Status == VerificationReportStatus.Satisfactory);
        // aynı gemi + dönemin (kısmi) FEU raporlarının ICB'leri de listelenir
        var sameShip = db.EmissionReports.Where(r => r.ShipId == report.ShipId && r.Regime == Regime.FuelEu && r.Period == report.Period).Select(r => r.Id);
        var list = await db.InitialComplianceBalances.Where(i => sameShip.Contains(i.ReportId)).OrderByDescending(i => i.CreatedAt).ToListAsync();
        IcbInputs? inputs = null;
        if (!string.IsNullOrEmpty(report.IcbInputsJson))
            try { inputs = JsonSerializer.Deserialize<IcbInputs>(report.IcbInputsJson, IcbJson); } catch (JsonException) { inputs = null; }
        return new IcbOverview(canEdit, canEdit && report.Status == EmissionReportStatus.Dogrulandi && vrSatisfactory,
            report.PartialFrom is not null, inputs, list.Select(IcbView.From).ToList());
    }

    public async Task<Result<IcbInputsSaved>> SaveInputsAsync(Actor actor, Guid id, IcbInputs req)
    {
        var (report, _, _, error) = await EditorAsync(actor, id);
        if (error is not null) return error;
        if (ValidateInputs(req.BankedSurplus, req.AdvanceSurplus, req.PenaltyYears, req.NonCompliantPortCalls) is { } m) return Error.Invalid(m);
        report!.IcbInputsJson = JsonSerializer.Serialize(req, IcbJson);
        await db.SaveChangesAsync();
        return new IcbInputsSaved(req);
    }

    public async Task<Result<bool>> ResetInputsAsync(Actor actor, Guid id)
    {
        var (report, _, _, error) = await EditorAsync(actor, id);
        if (error is not null) return error;
        report!.IcbInputsJson = null;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<Result<IcbView>> GenerateAsync(Actor actor, Guid id, IcbGenerateRequest req)
    {
        var (report, who, entity, error) = await EditorAsync(actor, id);
        if (error is not null) return error;
        // ICB belgesi bağlayıcıdır: girdileri hazırlayıcı hazırlar, belgeyi onaylayıcı üretir
        if (!actor.CanApprove) return Error.Forbidden(Actor.ApproverRequiredMessage, ErrorCodes.ApproverRequired);
        if (report!.Status != EmissionReportStatus.Dogrulandi
            || !await db.VerificationReports.AnyAsync(v => v.ReportId == id && v.Status == VerificationReportStatus.Satisfactory))
            return Error.Conflict("The Initial Compliance Balance can only be generated when the FuelEU Report and its Verification Report are Satisfactory.");
        if (ValidateInputs(req.BankedSurplus, req.AdvanceSurplus, req.PenaltyYears, req.NonCompliantPortCalls) is { } m) return Error.Invalid(m);
        if ((req.Observations ?? "").Length > 2000) return Error.Invalid("Observations are too long.");
        foreach (var v in new[] { req.GhgIntensity, req.EnergyExclOps, req.EnergyRfnbo, req.EnergyOps, req.EnergySse, req.Icb })
            if (double.IsNaN(v) || double.IsInfinity(v)) return Error.Invalid("Invalid values.");
        if (req.GhgIntensity is < 0 or > 1000 || req.EnergyExclOps < 0 || req.EnergyRfnbo < 0 || req.EnergyOps < 0 || req.EnergySse < 0)
            return Error.Invalid("GHG intensity and energy amounts must be zero or positive.");
        // B23: ICB istemciden olduğu gibi alınmaz. Doğrulayıcı THETIS'teki gibi düzeltebilir; ancak hesaplanandan
        // farklıysa gerekçe zorunludur ve hesaplanan değer kayda not edilir.
        var computed = ComputeIcb(report.Period, req.GhgIntensity, req.EnergyExclOps, req.EnergyOps);
        var corrected = Math.Abs(req.Icb - computed) > 0.01;
        if (corrected && string.IsNullOrWhiteSpace(req.Observations))
            return new Error(ErrorKind.Invalid,
                $"The entered Initial Compliance Balance differs from the calculated value ({computed:0.00} t CO2eq). Please explain the correction in Observations.",
                Extra: new Dictionary<string, object?> { ["calculated"] = computed });
        var observations = corrected
            ? $"Calculated ICB: {computed:0.00} t CO2eq; corrected by the verifier to {req.Icb:0.00}. {req.Observations!.Trim()}"
            : string.IsNullOrWhiteSpace(req.Observations) ? null : req.Observations.Trim();
        // Ş6 / H57: yeni ICB üretilince aynı raporun önceki geçerli ICB'leri geçersiz olur (tek geçerli bakiye)
        await ReportAccess.InvalidateIcbAsync(db, id);
        var icb = new InitialComplianceBalance
        {
            ReportId = id, Version = (await db.InitialComplianceBalances.Where(i => i.ReportId == id).MaxAsync(i => (int?)i.Version) ?? 0) + 1,
            Partial = report.PartialFrom is not null, Period = report.Period, CreatedBy = who, EntityName = entity,
            Observations = observations,
            GhgIntensity = req.GhgIntensity, EnergyExclOps = req.EnergyExclOps, EnergyRfnbo = req.EnergyRfnbo, EnergyOps = req.EnergyOps,
            EnergySse = req.EnergySse, Icb = corrected ? req.Icb : computed, BankedSurplus = req.BankedSurplus, AdvanceSurplus = req.AdvanceSurplus,
            PenaltyYears = req.PenaltyYears, NonCompliantPortCalls = req.NonCompliantPortCalls,
        };
        db.InitialComplianceBalances.Add(icb);
        await db.SaveChangesAsync();
        return IcbView.From(icb);
    }

    private static string? ValidateInputs(double bank, double adv, int years, int calls) =>
        bank < 0 || adv < 0 || years < 0 || calls < 0 || years > 100 || calls > 100000 ? "Values must be zero or positive." : null;

    private async Task<(EmissionReport? report, string who, string entity, Error? error)> EditorAsync(Actor actor, Guid id)
    {
        if (actor.IsReadOnly) return (null, "", "", Error.Forbidden());
        var org = actor.Organization;
        var report = await access.Visible(db.EmissionReports, actor).FirstOrDefaultAsync(r => r.Id == id);
        if (report is null || report.Regime != Regime.FuelEu) return (null, "", "", Error.NotFound());
        if (!await CanVerifierGenerateIcb(report, org)) return (null, "", "", Error.Forbidden());
        var entity = await db.VerifierAssignments
            .Where(a => a.ShipId == report.ShipId && a.Regime == report.Regime && a.EndDate == null
                && (a.VerifierId == org.Id || a.Verifier.ParentOrganizationId == org.Id))
            .Select(a => a.Verifier.Name).FirstOrDefaultAsync() ?? org.Name;
        var user = actor.User;
        return (report, string.IsNullOrWhiteSpace(user.FullName) ? user.UserName ?? "" : user.FullName, entity, null);
    }
}
