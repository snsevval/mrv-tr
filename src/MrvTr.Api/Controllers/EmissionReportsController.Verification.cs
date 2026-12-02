using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Domain.Reporting;

namespace MrvTr.Api.Controllers;

/// <summary>
/// THETIS "Verification Report revision": doğrulayıcı VR belge sürümü üretir / düzenler / siler;
/// VR Satisfactory + DoC issue date → uygunluk belgesi (DoC). Şirket görüntüler ve indirir.
/// </summary>
public partial class EmissionReportsController
{
    public record VerificationReportRequest(
        string? MpReference, bool MpNotInThetis, DateOnly? VrDate, string? VrSignatory, string? StandardsUsed,
        DateOnly? DocIssueDate, string? DocSignatory, string? Observations,
        string? AllIssues, string? Procedures, string? Changes, string? VerificationStatement, string? Uncorrected, string? Recommendations,
        string? LeadAuditor = null, string? Auditors = null);

    private const string ErDocVersionNote = "ER document version generated";

    /// <summary>
    /// H41: DoC yalnız raporun GÜNCEL doğrulamasına ait en son VR için geçerlidir. Rapor revizyona açıldıysa ya da
    /// sonradan yeni VR üretildiyse önceki DoC "Invalid" olur (geçerli görünmez).
    /// </summary>
    internal static string? DocStatusFor(VerificationReport? v, bool current, DateOnly today) =>
        v is { Status: VerificationReportStatus.Satisfactory, DocIssueDate: not null }
            ? !current ? "Invalid" : v.DocExpiryDate >= today ? "Valid" : "Expired"
            : null;

    private static readonly string[] RevisionTriggers = [nameof(ErTrigger.YenidenDuzenle), nameof(ErTrigger.DuzeltmeIste)];
    private static readonly EmissionReportStatus[] VerifiedStatuses =
        [EmissionReportStatus.Dogrulandi, EmissionReportStatus.IdareyeSunuldu, EmissionReportStatus.IdariKararVerildi];

    /// <summary>Bu VR raporun güncel doğrulamasına mı ait? (en son sürüm + sonrasında revizyon açılmamış + rapor doğrulanmış durumda)</summary>
    private async Task<bool> IsCurrentVrAsync(VerificationReport v)
    {
        var report = await db.EmissionReports.AsNoTracking().FirstAsync(r => r.Id == v.ReportId);
        var latest = await db.VerificationReports.Where(x => x.ReportId == v.ReportId).MaxAsync(x => (int?)x.Version) ?? v.Version;
        var revisedAfter = await db.EmissionReportEvents.AnyAsync(e => e.EmissionReportId == v.ReportId && !e.Rejected
            && RevisionTriggers.Contains(e.Trigger) && e.At > v.CreatedAt);
        return v.Version == latest && !revisedAfter && VerifiedStatuses.Contains(report.Status);
    }

    private static object VrDto(VerificationReport v, bool current = true)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return new
        {
            v.Id, v.Version, v.CreatedAt, v.CreatedBy, v.EntityName, v.EditedAt, v.EditedBy,
            erStatus = v.ErStatus.ToString(), status = v.Status.ToString(),
            v.MpReference, v.MpNotInThetis, v.ErReference, v.VrDate, v.VrSignatory, v.StandardsUsed,
            v.DocIssueDate, v.DocExpiryDate, v.DocSignatory, v.Observations, v.LeadAuditor, v.Auditors,
            v.AllIssues, v.Procedures, v.Changes, v.VerificationStatement, v.Uncorrected, v.Recommendations,
            v.Misstatements, v.NonConformities,
            docStatus = DocStatusFor(v, current, today),
        };
    }

    /// <summary>Raporun belge sürümü referansı: "ER v4 / 16-01-2018".</summary>
    private async Task<string> ErReferenceAsync(Guid reportId)
    {
        var feu = await db.EmissionReports.Where(r => r.Id == reportId).Select(r => r.Regime == Regime.FuelEu).FirstOrDefaultAsync();
        var versions = await db.EmissionReportEvents
            .Where(e => e.EmissionReportId == reportId && !e.Rejected && e.Note != null && e.Note.StartsWith(ErDocVersionNote))
            .OrderBy(e => e.At).Select(e => e.At).ToListAsync();
        return versions.Count == 0 ? "" : $"{(feu ? "FEU RP" : "ER")} v{versions.Count} / {versions[^1]:dd-MM-yyyy}";
    }

    [HttpGet("{id:guid}/verification-reports")]
    public async Task<IActionResult> VerificationReports(Guid id)
    {
        var (_, org, error) = await ActorAsync();
        if (error is not null) return error;
        // H40: idare (ve bayrak devleti) kendisine sunulan raporun VR'lerini salt okunur görür
        if (org!.Type is not (OrganizationType.Sirket or OrganizationType.Dogrulayici or OrganizationType.YetkiliIdare)
            || !await Visible(db.EmissionReports, org).AnyAsync(r => r.Id == id)) return NotFound();
        var report = await db.EmissionReports.AsNoTracking().FirstAsync(r => r.Id == id);
        var list = await db.VerificationReports.Where(v => v.ReportId == id).OrderByDescending(v => v.Version).ToListAsync();
        var versionDtos = new List<object>();   // H41: her VR için DoC geçerliliği (sıralı — tek DbContext)
        foreach (var v in list) versionDtos.Add(VrDto(v, await IsCurrentVrAsync(v)));

        // "Generate VR document version" penceresi: MP referansları, imzacılar (doğrulayıcı hesabının kullanıcıları)
        var mpRefs = await db.MonitoringPlanDocumentVersions
            .Where(d => !d.Deleted && d.MonitoringPlan.ShipId == report.ShipId && d.MonitoringPlan.Regime == report.Regime)
            .OrderByDescending(d => d.At).Select(d => new { d.Number, d.At, planVersion = d.MonitoringPlan.Version }).ToListAsync();
        var isFeu = report.Regime == Regime.FuelEu;
        var signatories = org.Type == OrganizationType.Dogrulayici
            ? await db.Users.Where(u => u.OrganizationId == org.Id).OrderBy(u => u.FullName).Select(u => u.FullName ?? u.UserName!).ToListAsync()
            : [];
        var canEdit = org.Type == OrganizationType.Dogrulayici && await ReportVerifierAccredited(report, org.Id);
        // VR / DoC belgeleri için künye (gemi · şirket · doğrulayıcı + logo)
        var ship = await db.Ships.AsNoTracking().FirstAsync(s => s.Id == report.ShipId);
        var company = await db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == report.CompanyId);
        var verifier = await db.VerifierAssignments.Where(a => a.ShipId == report.ShipId && a.Regime == report.Regime && a.EndDate == null)
            .OrderByDescending(a => a.StartDate).Select(a => a.Verifier).FirstOrDefaultAsync();
        return Ok(new
        {
            canEdit,
            erStatus = report.Status.ToString(),
            vrStatus = VerificationReport.StatusFor(report.Status).ToString(),
            erReference = await ErReferenceAsync(id),
            docExpiryDate = VerificationReport.DocExpiryFor(report.Period),
            mpReferences = mpRefs.Select(m => isFeu ? $"FuelEU MP v{m.planVersion}.{m.Number} / {m.At:dd-MM-yyyy}" : $"MP v{m.Number} / {m.At:dd-MM-yyyy}"),
            regime = report.Regime.ToString(),
            signatories,
            versions = versionDtos,
            period = report.Period,
            ship = new { ship.Imo, ship.Name, ship.ShipType, ship.Flag },
            company = company is null ? null : new { company.Name, company.Address, company.City, company.Country, ppb = company.PrincipalPlaceOfBusiness, number = company.ImoCompanyNumber },
            verifier = verifier is null ? null : new { verifier.Name, verifier.Address, verifier.City, verifier.Country, ppb = verifier.PrincipalPlaceOfBusiness,
                nab = verifier.Nab, accreditationNumber = verifier.AccreditationNumber, verifier.Logo },
        });
    }

    private async Task<(EmissionReport? report, string user, string entity, IActionResult? error)> VrActorAsync(Guid id)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return (null, "", "", error);
        if (org!.Type != OrganizationType.Dogrulayici || user!.Role == OrgRole.SaltOkuyucu) return (null, "", "", Forbid());
        var report = await Visible(db.EmissionReports, org).FirstOrDefaultAsync(r => r.Id == id);
        if (report is null) return (null, "", "", NotFound());
        if (!await ReportVerifierAccredited(report, org.Id))
            return (null, "", "", StatusCode(403, new { message = "Verification reports can only be generated when the accreditation status is Accredited." }));
        var entity = await db.VerifierAssignments
            .Where(a => a.ShipId == report.ShipId && a.Regime == report.Regime
                && (a.VerifierId == org.Id || a.Verifier.ParentOrganizationId == org.Id) && a.EndDate == null)
            .Select(a => a.Verifier.Name).FirstOrDefaultAsync() ?? org.Name;
        return (report, string.IsNullOrWhiteSpace(user.FullName) ? user.UserName ?? "" : user.FullName, entity, null);
    }

    private IActionResult? ValidateVr(VerificationReportRequest req, VerificationReportStatus status, bool feu = false)
    {
        if (feu) status = VerificationReportStatus.PendingErAssessment;   // FuelEU VR'de DoC alanı yok
        if ((req.LeadAuditor ?? "").Length > 500 || (req.Auditors ?? "").Length > 1000)
            return UnprocessableEntity(new { message = "One or more fields are too long." });
        var missing = new List<string>();
        if (!req.MpNotInThetis && string.IsNullOrWhiteSpace(req.MpReference)) missing.Add("MP Reference");
        if (req.VrDate is null) missing.Add("VR Date");
        if (status == VerificationReportStatus.Satisfactory && req.DocIssueDate is null) missing.Add("DoC issue date");
        if (missing.Count > 0) return UnprocessableEntity(new { message = $"Please fill in the mandatory fields: {string.Join(", ", missing)}." });
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (req.VrDate > today) return UnprocessableEntity(new { message = "The VR date cannot be in the future." });
        if (req.DocIssueDate is { } d && (d < req.VrDate || d > today))
            return UnprocessableEntity(new { message = "The DoC issue date must be between the VR date and today." });
        foreach (var t in new[] { req.AllIssues, req.Procedures, req.Changes, req.VerificationStatement, req.Uncorrected, req.Recommendations, req.Observations })
            if ((t ?? "").Length > 8000) return UnprocessableEntity(new { message = "One or more texts are too long (max 8000 characters)." });
        if ((req.MpReference ?? "").Length > 100 || (req.VrSignatory ?? "").Length > 200 || (req.DocSignatory ?? "").Length > 200 || (req.StandardsUsed ?? "").Length > 500)
            return UnprocessableEntity(new { message = "One or more fields are too long." });
        return null;
    }

    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private static void ApplyVr(VerificationReport v, VerificationReportRequest req, int period, bool feu = false)
    {
        v.LeadAuditor = Clean(req.LeadAuditor); v.Auditors = Clean(req.Auditors);
        v.MpNotInThetis = req.MpNotInThetis;
        v.MpReference = req.MpNotInThetis ? null : Clean(req.MpReference);
        v.VrDate = req.VrDate!.Value; v.VrSignatory = Clean(req.VrSignatory); v.StandardsUsed = Clean(req.StandardsUsed);
        var satisfactory = v.Status == VerificationReportStatus.Satisfactory && !feu;
        v.DocIssueDate = satisfactory ? req.DocIssueDate : null;
        v.DocExpiryDate = satisfactory ? VerificationReport.DocExpiryFor(period) : null;
        v.DocSignatory = satisfactory ? Clean(req.DocSignatory) : null;
        v.Observations = Clean(req.Observations);
        v.AllIssues = Clean(req.AllIssues); v.Procedures = Clean(req.Procedures); v.Changes = Clean(req.Changes);
        v.VerificationStatement = Clean(req.VerificationStatement); v.Uncorrected = Clean(req.Uncorrected); v.Recommendations = Clean(req.Recommendations);
    }

    [HttpPost("{id:guid}/verification-reports")]
    public async Task<IActionResult> GenerateVerificationReport(Guid id, VerificationReportRequest req)
    {
        var (report, who, entity, error) = await VrActorAsync(id);
        if (error is not null) return error;
        var status = VerificationReport.StatusFor(report!.Status);
        var feu = report.Regime == Regime.FuelEu;
        if (ValidateVr(req, status, feu) is { } bad) return bad;
        var open = await db.ReportFindings.Where(f => f.ReportId == id && f.Status == FindingStatus.Open)
            .GroupBy(f => f.Finding).Select(g => new { g.Key, n = g.Count() }).ToListAsync();
        var v = new VerificationReport
        {
            ReportId = id, Version = (await db.VerificationReports.Where(x => x.ReportId == id).MaxAsync(x => (int?)x.Version) ?? 0) + 1,
            CreatedBy = who, EditedBy = who, EntityName = entity, ErStatus = report.Status, Status = status,
            ErReference = await ErReferenceAsync(id),
            Misstatements = open.FirstOrDefault(o => o.Key == FindingType.Misstatement)?.n ?? 0,
            NonConformities = open.FirstOrDefault(o => o.Key == FindingType.NonConformity)?.n ?? 0,
        };
        ApplyVr(v, req, report.Period, feu);
        db.VerificationReports.Add(v);
        await db.SaveChangesAsync();
        return Ok(VrDto(v, await IsCurrentVrAsync(v)));
    }

    [HttpPut("{id:guid}/verification-reports/{vrId:guid}")]
    public async Task<IActionResult> EditVerificationReport(Guid id, Guid vrId, VerificationReportRequest req)
    {
        var (report, who, _, error) = await VrActorAsync(id);
        if (error is not null) return error;
        var v = await db.VerificationReports.FirstOrDefaultAsync(x => x.Id == vrId && x.ReportId == id);
        if (v is null) return NotFound();
        var feuEdit = report!.Regime == Regime.FuelEu;
        if (ValidateVr(req, v.Status, feuEdit) is { } bad) return bad;
        ApplyVr(v, req, report.Period, feuEdit);
        v.EditedAt = DateTime.UtcNow; v.EditedBy = who;
        await db.SaveChangesAsync();
        return Ok(VrDto(v, await IsCurrentVrAsync(v)));
    }

    [HttpDelete("{id:guid}/verification-reports/{vrId:guid}")]
    public async Task<IActionResult> DeleteVerificationReport(Guid id, Guid vrId)
    {
        var (_, _, _, error) = await VrActorAsync(id);
        if (error is not null) return error;
        var v = await db.VerificationReports.FirstOrDefaultAsync(x => x.Id == vrId && x.ReportId == id);
        if (v is null) return NotFound();
        db.VerificationReports.Remove(v);
        await db.SaveChangesAsync();
        return NoContent();
    }
}
