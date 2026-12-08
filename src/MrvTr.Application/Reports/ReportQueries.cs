using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Annual;
using MrvTr.Application.Common;
using MrvTr.Application.Sources;
using MrvTr.Domain;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Reports;

/// <summary>Emisyon raporu okuma: liste, detay, güncel belge ve sürüm içeriği — hepsi aktörün görebildiğiyle sınırlı.</summary>
public sealed class ReportQueries(MrvTrDbContext db, ReportAccess access, ReportContent content)
{
    private static DateOnly Today => TurkeyTime.Today;

    public async Task<ReportList> ListAsync(Actor actor)
    {
        var plans = await access.Visible(db.EmissionReports.Include(r => r.Ship), actor)
            .OrderByDescending(r => r.UpdatedAt).Select(r => new
            {
                r.Id, r.ShipId, r.CompanyId, imo = r.Ship.Imo, shipName = r.Ship.Name, regime = r.Regime.ToString(),
                r.Period, r.Revision, status = r.Status.ToString(), r.Total, r.UpdatedAt, r.PartialFrom, r.PartialTo,
            }).ToListAsync();
        // Kısmi rapor: aynı şirketin o dönemki yıllık kaydı tam yılı kapsamıyorsa tarih aralığı (THETIS My Fleet)
        var shipIds = plans.Select(p => p.ShipId).Distinct().ToList();
        var annual = await db.AnnualEmissions.AsNoTracking().Where(a => shipIds.Contains(a.ShipId)).ToListAsync();
        var reportIds = plans.Select(p => p.Id).ToList();
        var lastVr = (await db.VerificationReports.AsNoTracking().Where(v => reportIds.Contains(v.ReportId)).ToListAsync())
            .GroupBy(v => v.ReportId).ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.Version).First());
        var today = Today;
        // H41: son revizyon açılış anı (DoC bundan önce üretildiyse geçersiz)
        var revisedAt = (await db.EmissionReportEvents.AsNoTracking()
                .Where(e => reportIds.Contains(e.EmissionReportId) && !e.Rejected && VerificationRules.RevisionTriggers.Contains(e.Trigger))
                .GroupBy(e => e.EmissionReportId).Select(g => new { g.Key, at = g.Max(e => e.At) }).ToListAsync())
            .ToDictionary(x => x.Key, x => x.at);
        var reports = plans.Select(p =>
        {
            var record = p.regime == nameof(Regime.Mrv)
                ? annual.FirstOrDefault(a => a.ShipId == p.ShipId && a.CompanyId == p.CompanyId && a.Period == p.Period) : null;
            var range = record is null ? ((DateOnly, DateOnly, bool)?)null : AnnualRecords.Range(record);
            var partial = range is { Item3: true };
            var status = Enum.Parse<EmissionReportStatus>(p.status);
            lastVr.TryGetValue(p.Id, out var vr);
            var vrCurrent = vr is not null && VerificationRules.VerifiedStatuses.Contains(status)
                && !(revisedAt.TryGetValue(p.Id, out var rev) && rev > vr.CreatedAt);
            return new ReportListItem(
                p.Id, p.imo, p.shipName, p.regime, p.Period, p.Revision, p.status, p.Total, p.UpdatedAt,
                PartialFrom: partial ? range!.Value.Item1 : p.PartialFrom,
                PartialTo: partial ? range!.Value.Item2 : p.PartialTo,
                // H41: VR yalnız raporun güncel doğrulamasına aitse durumunu taşır; Not Compliant / revizyon sonrası
                // durum rapordan türetilir ve eski DoC tarihleri gösterilmez
                VrStatus: vrCurrent ? vr!.Status.ToString() : vr is null ? null : VerificationReport.StatusFor(status).ToString(),
                VrVersion: vr?.Version,
                DocStatus: VerificationRules.DocStatusFor(vr, vrCurrent, today),
                DocIssueDate: vrCurrent && vr!.Status == VerificationReportStatus.Satisfactory ? vr.DocIssueDate : null,
                DocExpiryDate: vrCurrent && vr!.Status == VerificationReportStatus.Satisfactory ? vr.DocExpiryDate : null);
        }).ToList();
        return new ReportList(reports.Count, reports);
    }

    public async Task<Result<ReportDetail>> GetAsync(Actor actor, Guid id)
    {
        if (!await access.Visible(db.EmissionReports, actor).AnyAsync(r => r.Id == id)) return Error.NotFound();
        return await DetailAsync(id, actor) is { } detail ? detail : Error.NotFound();
    }

    /// <summary>Raporun güncel içeriği, sürüm belgesiyle aynı biçimde (resmî PDF çıktısı için).</summary>
    public async Task<Result<string>> DocumentAsync(Actor actor, Guid id)
    {
        var report = await access.Visible(db.EmissionReports, actor).AsNoTracking().FirstOrDefaultAsync(r => r.Id == id);
        return report is null ? Error.NotFound() : await content.SnapshotAsync(report);
    }

    /// <summary>B1: belge sürümünün / geçişin saklanan içeriği (rapor görünürlüğüne bağlı).</summary>
    public async Task<Result<string>> VersionSnapshotAsync(Actor actor, Guid id, Guid eventId)
    {
        if (!await access.Visible(db.EmissionReports, actor).AnyAsync(r => r.Id == id)) return Error.NotFound();
        var snap = await db.EmissionReportEvents.AsNoTracking()
            .Where(e => e.Id == eventId && e.EmissionReportId == id && !e.Rejected).Select(e => e.Snapshot).FirstOrDefaultAsync();
        return snap is null ? Error.NotFound("No stored content for this version.") : snap;
    }

    /// <summary>
    /// Rapor detayı, aktörün gözünden (hangi düğmeler açık, düzenleyebilir mi). Görünürlüğü ÇAĞIRAN denetler.
    /// <paramref name="annualFigures"/>: rapor yıllık kayıttan yeni oluşturulduysa göstergeler (yeniden okunmaz).
    /// </summary>
    public async Task<ReportDetail?> DetailAsync(Guid id, Actor actor, AnnualReportFigures? annualFigures = null)
    {
        var user = actor.User;
        var org = actor.Organization;
        var r = await db.EmissionReports.Include(x => x.Ship).Include(x => x.Company).Include(x => x.Events)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (r is null) return null;

        if (annualFigures is null && r.Regime == Regime.Mrv)
        {
            var annual = await db.AnnualEmissions.AsNoTracking().SingleOrDefaultAsync(record =>
                record.ShipId == r.ShipId && record.CompanyId == r.CompanyId && record.Period == r.Period &&
                record.RecordedAt <= r.UpdatedAt);
            if (annual is not null)
            {
                var figures = AnnualRecords.ReportFigures(annual);
                if (figures.Total is { } total && decimal.Round(total, 6, MidpointRounding.AwayFromZero) == r.Total)
                    annualFigures = figures;
            }
        }

        var voyageIds = db.Voyages.Where(v => v.ShipId == r.ShipId && v.CompanyId == r.CompanyId).Select(v => v.Id);
        var sourceVoyages = annualFigures?.SourceVoyages ?? await db.CalculationRecords
            .CountAsync(c => voyageIds.Contains(c.VoyageId) && c.Regime == r.Regime && c.Period == r.Period && c.IsCurrent);
        var today = Today;
        var verifier = await db.VerifierAssignments.AsNoTracking()
            .Where(a => a.ShipId == r.ShipId && a.Regime == r.Regime &&
                a.StartDate <= today && (a.EndDate == null || a.EndDate > today))
            .OrderByDescending(a => a.StartDate).ThenBy(a => a.Id)
            .Select(a => a.Verifier.Name).FirstOrDefaultAsync();
        var canEditEquipment = r.IsEditable && org.Type == OrganizationType.Sirket &&
            r.CompanyId == org.Id && user.Role != OrgRole.SaltOkuyucu &&
            await access.HasReportResponsibility(r, org.Id);
        var canDelete = canEditEquipment && (r.Status == EmissionReportStatus.Taslak || r.Status == EmissionReportStatus.DuzeltmeIstendi);
        var equipment = await db.MeasurementEquipment.AsNoTracking()
            .Where(item => item.EmissionReportId == id).OrderBy(item => item.CreatedAt).ThenBy(item => item.Id)
            .Select(item => new MeasurementEquipmentItem(item.Id, item.Name, item.AppliedTo, item.TechnicalDescription))
            .ToListAsync();
        var sources = (await db.EmissionSources.AsNoTracking()
            .Where(item => item.EmissionReportId == id).OrderBy(item => item.CreatedAt).ThenBy(item => item.Id)
            .ToListAsync()).Select(EmissionSourceItem.From).ToList();
        var infoRequestOpen = ReportTransitionService.InfoRequestOpen(r.Events);
        return new ReportDetail(
            r.Id, r.Ship.Imo, r.Ship.Name, r.Regime.ToString(), r.Company.Name, verifier, r.Ship.ShipType, r.Ship.Flag,
            canDelete, equipment, sources, canEditEquipment,
            r.Period, r.Revision, r.Status.ToString(), r.Total, r.IsEditable,
            Stale: r.IsEditable ? (await content.StaleAsync(r)).reason : null,
            r.PartialFrom, r.PartialTo,
            Content: r.ContentJson is null ? null : System.Text.Json.Nodes.JsonNode.Parse(r.ContentJson),
            sourceVoyages, annualFigures?.DistanceNm, annualFigures?.SeaHours, annualFigures?.FuelConsumption,
            r.CreatedAt, r.UpdatedAt,
            AvailableTriggers: EmissionReportWorkflow.TriggersFrom(r.Status)
                .Where(t => EmissionReportWorkflow.ActorFor(t) == org.Type)
                .Where(t => org.Type != OrganizationType.YetkiliIdare || string.IsNullOrWhiteSpace(org.Country))
                .Where(t => t != ErTrigger.EkBilgiYanitla || infoRequestOpen)
                // hazırlayıcıya bağlayıcı adımlar sunulmaz (sunucu ayrıca reddeder)
                .Where(t => !EmissionReportWorkflow.RequiresApprover(t) || user.Role is OrgRole.KurumYoneticisi or OrgRole.Onaylayici)
                .Select(t => t.ToString()).ToList(),
            infoRequestOpen,
            Events: r.Events.OrderBy(e => e.At).Select(e => new ReportEventItem(
                e.Id, e.Snapshot != null, e.FromStatus.ToString(), e.ToStatus.ToString(), e.Trigger, e.StepCode, e.RevisionAfter,
                e.ActorOrgType.ToString(), e.ActorOrgName, e.Rejected, e.Note, e.At)).ToList());
    }
}
