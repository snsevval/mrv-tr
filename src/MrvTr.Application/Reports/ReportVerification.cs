using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Common;
using MrvTr.Domain;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Reports;

public sealed record VerificationReportRequest(
    string? MpReference, bool MpNotInThetis, DateOnly? VrDate, string? VrSignatory, string? StandardsUsed,
    DateOnly? DocIssueDate, string? DocSignatory, string? Observations,
    string? AllIssues, string? Procedures, string? Changes, string? VerificationStatement, string? Uncorrected, string? Recommendations,
    string? LeadAuditor = null, string? Auditors = null);

public sealed record VerificationReportView(
    Guid Id, int Version, DateTime CreatedAt, string CreatedBy, string EntityName, DateTime EditedAt, string EditedBy,
    string ErStatus, string Status, string? MpReference, bool MpNotInThetis, string ErReference, DateOnly VrDate, string? VrSignatory,
    string? StandardsUsed, DateOnly? DocIssueDate, DateOnly? DocExpiryDate, string? DocSignatory, string? Observations,
    string? LeadAuditor, string? Auditors, string? AllIssues, string? Procedures, string? Changes, string? VerificationStatement,
    string? Uncorrected, string? Recommendations, int Misstatements, int NonConformities, string? DocStatus)
{
    public static VerificationReportView From(VerificationReport v, bool current) => new(
        v.Id, v.Version, v.CreatedAt, v.CreatedBy, v.EntityName, v.EditedAt, v.EditedBy, v.ErStatus.ToString(), v.Status.ToString(),
        v.MpReference, v.MpNotInThetis, v.ErReference, v.VrDate, v.VrSignatory, v.StandardsUsed, v.DocIssueDate, v.DocExpiryDate,
        v.DocSignatory, v.Observations, v.LeadAuditor, v.Auditors, v.AllIssues, v.Procedures, v.Changes, v.VerificationStatement,
        v.Uncorrected, v.Recommendations, v.Misstatements, v.NonConformities,
        VerificationRules.DocStatusFor(v, current, TurkeyTime.Today));
}

public sealed record VrShip(string Imo, string Name, string? ShipType, string? Flag);
public sealed record VrCompany(string Name, string? Address, string? City, string? Country, string? Ppb, string? Number);
public sealed record VrVerifier(string Name, string? Address, string? City, string? Country, string? Ppb, string? Nab,
    string? AccreditationNumber, string? Logo);

/// <summary>"Verification Report revision" sekmesi: sürümler + "Generate VR document version" penceresinin verisi + belge künyesi.</summary>
public sealed record VerificationOverview(
    bool CanEdit, string ErStatus, string VrStatus, string ErReference, DateOnly? DocExpiryDate, IEnumerable<string> MpReferences,
    string Regime, IReadOnlyList<string> Signatories, IReadOnlyList<VerificationReportView> Versions, int Period,
    VrShip Ship, VrCompany? Company, VrVerifier? Verifier);

/// <summary>
/// THETIS "Verification Report revision": doğrulayıcı VR belge sürümü üretir / düzenler / siler;
/// VR Satisfactory + DoC issue date → uygunluk belgesi (DoC). Şirket görüntüler ve indirir; idare sunulmuş raporda okur.
/// </summary>
public sealed class ReportVerification(MrvTrDbContext db, ReportAccess access)
{
    private const string ErDocVersionNote = "ER document version generated";

    /// <summary>
    /// H41: DoC yalnız raporun GÜNCEL doğrulamasına ait en son VR için geçerlidir. Rapor revizyona açıldıysa ya da
    /// sonradan yeni VR üretildiyse önceki DoC "Invalid" olur.
    /// </summary>
    private async Task<bool> IsCurrentAsync(VerificationReport v)
    {
        var report = await db.EmissionReports.AsNoTracking().FirstAsync(r => r.Id == v.ReportId);
        var latest = await db.VerificationReports.Where(x => x.ReportId == v.ReportId).MaxAsync(x => (int?)x.Version) ?? v.Version;
        var revisedAfter = await db.EmissionReportEvents.AnyAsync(e => e.EmissionReportId == v.ReportId && !e.Rejected
            && VerificationRules.RevisionTriggers.Contains(e.Trigger) && e.At > v.CreatedAt);
        return v.Version == latest && !revisedAfter && VerificationRules.VerifiedStatuses.Contains(report.Status);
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

    public async Task<Result<VerificationOverview>> OverviewAsync(Actor actor, Guid id)
    {
        var org = actor.Organization;
        // H40: idare (ve bayrak devleti) kendisine sunulan raporun VR'lerini salt okunur görür
        if (org.Type is not (OrganizationType.Sirket or OrganizationType.Dogrulayici or OrganizationType.YetkiliIdare)
            || !await access.Visible(db.EmissionReports, actor).AnyAsync(r => r.Id == id)) return Error.NotFound();
        var report = await db.EmissionReports.AsNoTracking().FirstAsync(r => r.Id == id);
        var list = await db.VerificationReports.Where(v => v.ReportId == id).OrderByDescending(v => v.Version).ToListAsync();
        var versions = new List<VerificationReportView>();   // H41: her VR için DoC geçerliliği (sıralı — tek DbContext)
        foreach (var v in list) versions.Add(VerificationReportView.From(v, await IsCurrentAsync(v)));

        // "Generate VR document version" penceresi: MP referansları, imzacılar (doğrulayıcı hesabının kullanıcıları)
        var mpRefs = await db.MonitoringPlanDocumentVersions
            .Where(d => !d.Deleted && d.MonitoringPlan.ShipId == report.ShipId && d.MonitoringPlan.Regime == report.Regime)
            .OrderByDescending(d => d.At).Select(d => new { d.Number, d.At, planVersion = d.MonitoringPlan.Version }).ToListAsync();
        var isFeu = report.Regime == Regime.FuelEu;
        var signatories = org.Type == OrganizationType.Dogrulayici
            ? await db.Users.Where(u => u.OrganizationId == org.Id).OrderBy(u => u.FullName).Select(u => u.FullName ?? u.UserName!).ToListAsync()
            : [];
        var canEdit = org.Type == OrganizationType.Dogrulayici && await access.ReportVerifierAccredited(report, org.Id);
        // VR / DoC belgeleri için künye (gemi · şirket · doğrulayıcı + logo)
        var ship = await db.Ships.AsNoTracking().FirstAsync(s => s.Id == report.ShipId);
        var company = await db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == report.CompanyId);
        var verifier = await db.VerifierAssignments.Where(a => a.ShipId == report.ShipId && a.Regime == report.Regime && a.EndDate == null)
            .OrderByDescending(a => a.StartDate).Select(a => a.Verifier).FirstOrDefaultAsync();
        return new VerificationOverview(
            canEdit, report.Status.ToString(), VerificationReport.StatusFor(report.Status).ToString(), await ErReferenceAsync(id),
            VerificationReport.DocExpiryFor(report.Period),
            mpRefs.Select(m => isFeu ? $"FuelEU MP v{m.planVersion}.{m.Number} / {m.At:dd-MM-yyyy}" : $"MP v{m.Number} / {m.At:dd-MM-yyyy}").ToList(),
            report.Regime.ToString(), signatories, versions, report.Period,
            new VrShip(ship.Imo, ship.Name, ship.ShipType, ship.Flag),
            company is null ? null : new VrCompany(company.Name, company.Address, company.City, company.Country, company.PrincipalPlaceOfBusiness, company.ImoCompanyNumber),
            verifier is null ? null : new VrVerifier(verifier.Name, verifier.Address, verifier.City, verifier.Country, verifier.PrincipalPlaceOfBusiness,
                verifier.Nab, verifier.AccreditationNumber, verifier.Logo));
    }

    public async Task<Result<VerificationReportView>> GenerateAsync(Actor actor, Guid id, VerificationReportRequest req)
    {
        var (report, who, entity, error) = await VerifierAsync(actor, id);
        if (error is not null) return error;
        var status = VerificationReport.StatusFor(report!.Status);
        var feu = report.Regime == Regime.FuelEu;
        if (Validate(req, status, feu) is { } bad) return bad;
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
        Apply(v, req, report.Period, feu);
        db.VerificationReports.Add(v);
        await db.SaveChangesAsync();
        return VerificationReportView.From(v, await IsCurrentAsync(v));
    }

    public async Task<Result<VerificationReportView>> EditAsync(Actor actor, Guid id, Guid vrId, VerificationReportRequest req)
    {
        var (report, who, _, error) = await VerifierAsync(actor, id);
        if (error is not null) return error;
        var v = await db.VerificationReports.FirstOrDefaultAsync(x => x.Id == vrId && x.ReportId == id);
        if (v is null) return Error.NotFound();
        var feu = report!.Regime == Regime.FuelEu;
        if (Validate(req, v.Status, feu) is { } bad) return bad;
        Apply(v, req, report.Period, feu);
        v.EditedAt = DateTime.UtcNow; v.EditedBy = who;
        await db.SaveChangesAsync();
        return VerificationReportView.From(v, await IsCurrentAsync(v));
    }

    public async Task<Result<bool>> DeleteAsync(Actor actor, Guid id, Guid vrId)
    {
        var (_, _, _, error) = await VerifierAsync(actor, id);
        if (error is not null) return error;
        var v = await db.VerificationReports.FirstOrDefaultAsync(x => x.Id == vrId && x.ReportId == id);
        if (v is null) return Error.NotFound();
        db.VerificationReports.Remove(v);
        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>VR'yi yalnız raporu gören, bu rejimde akredite doğrulayıcı üretir / düzenler / siler.</summary>
    private async Task<(EmissionReport? report, string user, string entity, Error? error)> VerifierAsync(Actor actor, Guid id)
    {
        var org = actor.Organization;
        if (org.Type != OrganizationType.Dogrulayici || actor.IsReadOnly) return (null, "", "", Error.Forbidden());
        var report = await access.Visible(db.EmissionReports, actor).FirstOrDefaultAsync(r => r.Id == id);
        if (report is null) return (null, "", "", Error.NotFound());
        if (!await access.ReportVerifierAccredited(report, org.Id))
            return (null, "", "", Error.Forbidden("Verification reports can only be generated when the accreditation status is Accredited."));
        var entity = await db.VerifierAssignments
            .Where(a => a.ShipId == report.ShipId && a.Regime == report.Regime
                && (a.VerifierId == org.Id || a.Verifier.ParentOrganizationId == org.Id) && a.EndDate == null)
            .Select(a => a.Verifier.Name).FirstOrDefaultAsync() ?? org.Name;
        var user = actor.User;
        return (report, string.IsNullOrWhiteSpace(user.FullName) ? user.UserName ?? "" : user.FullName, entity, null);
    }

    private static Error? Validate(VerificationReportRequest req, VerificationReportStatus status, bool feu)
    {
        if (feu) status = VerificationReportStatus.PendingErAssessment;   // FuelEU VR'de DoC alanı yok
        if ((req.LeadAuditor ?? "").Length > 500 || (req.Auditors ?? "").Length > 1000) return Error.Invalid("One or more fields are too long.");
        var missing = new List<string>();
        if (!req.MpNotInThetis && string.IsNullOrWhiteSpace(req.MpReference)) missing.Add("MP Reference");
        if (req.VrDate is null) missing.Add("VR Date");
        if (status == VerificationReportStatus.Satisfactory && req.DocIssueDate is null) missing.Add("DoC issue date");
        if (missing.Count > 0) return Error.Invalid($"Please fill in the mandatory fields: {string.Join(", ", missing)}.");
        var today = TurkeyTime.Today;
        if (req.VrDate > today) return Error.Invalid("The VR date cannot be in the future.");
        if (req.DocIssueDate is { } d && (d < req.VrDate || d > today))
            return Error.Invalid("The DoC issue date must be between the VR date and today.");
        foreach (var t in new[] { req.AllIssues, req.Procedures, req.Changes, req.VerificationStatement, req.Uncorrected, req.Recommendations, req.Observations })
            if ((t ?? "").Length > 8000) return Error.Invalid("One or more texts are too long (max 8000 characters).");
        if ((req.MpReference ?? "").Length > 100 || (req.VrSignatory ?? "").Length > 200 || (req.DocSignatory ?? "").Length > 200 || (req.StandardsUsed ?? "").Length > 500)
            return Error.Invalid("One or more fields are too long.");
        return null;
    }

    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private static void Apply(VerificationReport v, VerificationReportRequest req, int period, bool feu)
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
}
