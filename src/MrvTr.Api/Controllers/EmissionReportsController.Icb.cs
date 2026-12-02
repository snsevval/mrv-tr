using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Domain.Reporting;

namespace MrvTr.Api.Controllers;

/// <summary>
/// THETIS FuelEU "Energy GHG Intensity" sekmesi: sağdaki düzeltilebilir değerler (ICB, Banked surplus, Advance surplus,
/// cezalı ardışık yıl sayısı, uyumsuz liman uğrağı sayısı) ve "Generate Initial Compliance Balance document version".
/// </summary>
public partial class EmissionReportsController
{
    public record IcbInputs(double? Icb, double BankedSurplus, double AdvanceSurplus, int PenaltyYears, int NonCompliantPortCalls);
    public record IcbGenerateRequest(double GhgIntensity, double EnergyExclOps, double EnergyRfnbo, double EnergyOps, double EnergySse,
        double Icb, double BankedSurplus, double AdvanceSurplus, int PenaltyYears, int NonCompliantPortCalls, string? Observations);

    private static readonly JsonSerializerOptions IcbJson = new(JsonSerializerDefaults.Web);

    /// <summary>FEU raporunda bir işlem yapıldı: mevcut ICB'ler geçersiz (THETIS).</summary>
    internal static Task InvalidateIcbAsync(Infrastructure.Persistence.MrvTrDbContext db, Guid reportId) =>
        db.InitialComplianceBalances.Where(i => i.ReportId == reportId && i.Status == IcbStatus.Valid)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, IcbStatus.Invalid));

    private static object IcbDto(InitialComplianceBalance i) => new
    {
        i.Id, i.ReportId, i.Version, partial = i.Partial, i.Period, status = i.Status.ToString(), i.CreatedAt, i.CreatedBy, i.EntityName, i.Observations,
        i.GhgIntensity, i.EnergyExclOps, i.EnergyRfnbo, i.EnergyOps, i.EnergySse, i.Icb, i.BankedSurplus, i.AdvanceSurplus, i.PenaltyYears, i.NonCompliantPortCalls,
    };

    private async Task<bool> CanVerifierGenerateIcb(EmissionReport report, Domain.Organization org) =>
        org.Type == OrganizationType.Dogrulayici && report.Regime == Regime.FuelEu
        && await AssignedVerifierAccredited(report.ShipId, report.Regime, org.Id);

    [HttpGet("{id:guid}/icb")]
    public async Task<IActionResult> Icb(Guid id)
    {
        var (_, org, error) = await ActorAsync();
        if (error is not null) return error;
        var report = await Visible(db.EmissionReports, org!).FirstOrDefaultAsync(r => r.Id == id);
        if (report is null || report.Regime != Regime.FuelEu || org!.Type is not (OrganizationType.Sirket or OrganizationType.Dogrulayici)) return NotFound();
        var canEdit = await CanVerifierGenerateIcb(report, org);
        var vrSatisfactory = await db.VerificationReports.AnyAsync(v => v.ReportId == id && v.Status == VerificationReportStatus.Satisfactory);
        // aynı gemi + dönemin (kısmi) FEU raporlarının ICB'leri de listelenir
        var sameShip = db.EmissionReports.Where(r => r.ShipId == report.ShipId && r.Regime == Regime.FuelEu && r.Period == report.Period).Select(r => r.Id);
        var list = await db.InitialComplianceBalances.Where(i => sameShip.Contains(i.ReportId)).OrderByDescending(i => i.CreatedAt).ToListAsync();
        IcbInputs? inputs = null;
        if (!string.IsNullOrEmpty(report.IcbInputsJson))
            try { inputs = JsonSerializer.Deserialize<IcbInputs>(report.IcbInputsJson, IcbJson); } catch (JsonException) { inputs = null; }
        return Ok(new
        {
            canEdit,
            canGenerate = canEdit && report.Status == EmissionReportStatus.Dogrulandi && vrSatisfactory,
            partial = report.PartialFrom is not null,
            inputs,
            versions = list.Select(IcbDto),
        });
    }

    private async Task<(EmissionReport? report, string who, string entity, IActionResult? error)> IcbActorAsync(Guid id)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return (null, "", "", error);
        if (user!.Role == OrgRole.SaltOkuyucu) return (null, "", "", Forbid());
        var report = await Visible(db.EmissionReports, org!).FirstOrDefaultAsync(r => r.Id == id);
        if (report is null || report.Regime != Regime.FuelEu) return (null, "", "", NotFound());
        if (!await CanVerifierGenerateIcb(report, org!)) return (null, "", "", Forbid());
        var entity = await db.VerifierAssignments
            .Where(a => a.ShipId == report.ShipId && a.Regime == report.Regime && a.EndDate == null
                && (a.VerifierId == org!.Id || a.Verifier.ParentOrganizationId == org.Id))
            .Select(a => a.Verifier.Name).FirstOrDefaultAsync() ?? org!.Name;
        return (report, string.IsNullOrWhiteSpace(user.FullName) ? user.UserName ?? "" : user.FullName, entity, null);
    }

    /// <summary>FuelEU GHG yoğunluğu hedefi (gCO2eq/MJ): 91,16 referansından dönemin azaltım oranı kadar düşük.</summary>
    internal static double FeuTarget(int year) => 91.16 * (1 - (year >= 2050 ? 0.8 : year >= 2045 ? 0.62 : year >= 2040 ? 0.31
        : year >= 2035 ? 0.145 : year >= 2030 ? 0.06 : 0.02));

    /// <summary>B23: ICB sunucuda hesaplanır = (hedef − gerçek yoğunluk) × toplam enerji / 1000 [t CO2eq].</summary>
    internal static double ComputeIcb(int period, double ghgIntensity, double energyExclOps, double energyOps) =>
        Math.Round((FeuTarget(period) - ghgIntensity) * (energyExclOps + energyOps) / 1000, 2);

    private static string? ValidateIcbInputs(double bank, double adv, int years, int calls) =>
        bank < 0 || adv < 0 || years < 0 || calls < 0 || years > 100 || calls > 100000 ? "Values must be zero or positive." : null;

    [HttpPut("{id:guid}/icb-inputs")]
    public async Task<IActionResult> SaveIcbInputs(Guid id, IcbInputs req)
    {
        var (report, _, _, error) = await IcbActorAsync(id);
        if (error is not null) return error;
        if (ValidateIcbInputs(req.BankedSurplus, req.AdvanceSurplus, req.PenaltyYears, req.NonCompliantPortCalls) is { } m)
            return UnprocessableEntity(new { message = m });
        report!.IcbInputsJson = JsonSerializer.Serialize(req, IcbJson);
        await db.SaveChangesAsync();
        return Ok(new { inputs = req });
    }

    [HttpDelete("{id:guid}/icb-inputs")]
    public async Task<IActionResult> ResetIcbInputs(Guid id)
    {
        var (report, _, _, error) = await IcbActorAsync(id);
        if (error is not null) return error;
        report!.IcbInputsJson = null;
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("{id:guid}/icb")]
    public async Task<IActionResult> GenerateIcb(Guid id, IcbGenerateRequest req)
    {
        var (report, who, entity, error) = await IcbActorAsync(id);
        if (error is not null) return error;
        if (report!.Status != EmissionReportStatus.Dogrulandi
            || !await db.VerificationReports.AnyAsync(v => v.ReportId == id && v.Status == VerificationReportStatus.Satisfactory))
            return Conflict(new { message = "The Initial Compliance Balance can only be generated when the FuelEU Report and its Verification Report are Satisfactory." });
        if (ValidateIcbInputs(req.BankedSurplus, req.AdvanceSurplus, req.PenaltyYears, req.NonCompliantPortCalls) is { } m)
            return UnprocessableEntity(new { message = m });
        if ((req.Observations ?? "").Length > 2000) return UnprocessableEntity(new { message = "Observations are too long." });
        foreach (var v in new[] { req.GhgIntensity, req.EnergyExclOps, req.EnergyRfnbo, req.EnergyOps, req.EnergySse, req.Icb })
            if (double.IsNaN(v) || double.IsInfinity(v)) return UnprocessableEntity(new { message = "Invalid values." });
        if (req.GhgIntensity is < 0 or > 1000 || req.EnergyExclOps < 0 || req.EnergyRfnbo < 0 || req.EnergyOps < 0 || req.EnergySse < 0)
            return UnprocessableEntity(new { message = "GHG intensity and energy amounts must be zero or positive." });
        // B23: ICB istemciden olduğu gibi alınmaz. Doğrulayıcı THETIS'teki gibi düzeltebilir; ancak hesaplanandan
        // farklıysa gerekçe zorunludur ve hesaplanan değer kayda not edilir.
        var computed = ComputeIcb(report.Period, req.GhgIntensity, req.EnergyExclOps, req.EnergyOps);
        var corrected = Math.Abs(req.Icb - computed) > 0.01;
        if (corrected && string.IsNullOrWhiteSpace(req.Observations))
            return UnprocessableEntity(new { message = $"The entered Initial Compliance Balance differs from the calculated value ({computed:0.00} t CO2eq). Please explain the correction in Observations.", calculated = computed });
        var observations = corrected
            ? $"Calculated ICB: {computed:0.00} t CO2eq; corrected by the verifier to {req.Icb:0.00}. {req.Observations!.Trim()}"
            : string.IsNullOrWhiteSpace(req.Observations) ? null : req.Observations.Trim();
        // Ş6 / H57: yeni ICB üretilince aynı raporun önceki geçerli ICB'leri geçersiz olur (tek geçerli bakiye)
        await InvalidateIcbAsync(db, id);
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
        return Ok(IcbDto(icb));
    }
}
