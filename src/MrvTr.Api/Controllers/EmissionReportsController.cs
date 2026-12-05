using MrvTr.Api.Hosting;
using MrvTr.Application.Common;
using MrvTr.Application.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Domain.Monitoring;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Controllers;

/// <summary>
/// Emisyon Raporu (ER) yaşam döngüsü — rapor Tablo 57 / Şekil 26 (S1–S14), YG-049…059. Durum yalnız
/// <see cref="EmissionReportWorkflow"/> üzerinden ilerler. Üç tarafın aynı belge üzerinde farklı
/// yetkiyle çalıştığı akış: şirket gönderir/yeniden düzenler/idareye sunar, doğrulayıcı doğrular,
/// idare karar verir. Listelenmeyen/izinsiz geçiş reddedilir ama olay günlüğüne kaydedilir (YG-051);
/// revizyon (n+1) yalnız yetkili düzeltme geçişlerinde bir kez açılır (YG-052); gönderimde içerik kilitlenir.
/// </summary>
[Authorize]
[ApiController]
[Route("api/emission-reports")]
public partial class EmissionReportsController(MrvTrDbContext db, MrvTr.Api.Services.ActorResolver actors,
    ReportAccess access, ReportTransitionService transitions, MrvTr.Api.Services.ReportContent reportContent) : ControllerBase
{
    // Rapor geçişinin kuralları servis katmanında (MrvTr.Application.Reports.ReportTransitionService),
    // bildirimler MrvTr.Api.Services.ReportNotifier'da. Aşağıdaki yönlendirmeler o tek kopyayı çağırır.
    private static bool InfoRequestOpen(IEnumerable<EmissionReportEvent> events) => ReportTransitionService.InfoRequestOpen(events);

    private static DateOnly Today => TurkeyTime.Today;

    public record CreateReportRequest(string Imo, Regime Regime, int Period, bool FromAnnual = false,
        DateOnly? PartialFrom = null, DateOnly? PartialTo = null);
    public record TransitionRequest(ErTrigger Trigger, string? Note);
    public record VersionRequest(string? Observations);

    private async Task<(ApplicationUser? user, Organization? org, IActionResult? error)> ActorAsync()
    {
        var (resolved, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return (null, null, error);
        actor = resolved!;
        flagScope = actor.FlagScope;
        return (actor.User, actor.Organization, null);
    }

    /// <summary>İsteği yapan (ActorAsync sonrası dolu).</summary>
    private Actor actor = null!;
    /// <summary>Bayrak devleti hesabı: yalnız kendi bayraklarındaki gemiler; diğerleri için null.</summary>
    private string[]? flagScope;

    // ---- B17: rapor işlemlerinde yetki raporun DÖNEMİNDEKİ ilişkiye göre — kurallar ReportAccess'te ----
    private static DateOnly ReportFrom(EmissionReport r) => ReportAccess.ReportFrom(r);
    private static DateOnly ReportTo(EmissionReport r) => ReportAccess.ReportTo(r);
    private Task<bool> HasReportResponsibility(EmissionReport r, Guid companyId) => access.HasReportResponsibility(r, companyId);
    private Task<bool> HasReportAssignment(EmissionReport r, Guid? verifierId) => access.HasReportAssignment(r, verifierId);
    private Task<bool> ReportVerifierAccredited(EmissionReport r, Guid accountId) => access.ReportVerifierAccredited(r, accountId);

    private Task<bool> HasActiveResponsibility(Guid shipId, Guid companyId, Regime regime) =>
        db.ResponsibilityPeriods.AnyAsync(rp => rp.ShipId == shipId && rp.CompanyId == companyId && rp.Scope == LegalScopes.Of(regime)
            && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));

    // THETIS: Pending akreditasyonla MP/ER görüntülenir; değerlendirme / doğrulama yalnız Accredited (Yetkili)
    private Task<bool> AssignedVerifierAccredited(Guid shipId, Regime regime, Guid accountId) =>
        db.VerifierAssignments.AnyAsync(a => a.ShipId == shipId && a.Regime == regime
            && (a.VerifierId == accountId || a.Verifier.ParentOrganizationId == accountId)
            && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today)
            && db.VerifierAuthorizations.Any(va => va.VerifierId == a.VerifierId && va.Regime == regime
                && va.Status == VerifierAuthorizationStatus.Yetkili && va.StartDate <= Today && (va.EndDate == null || va.EndDate > Today)));

    private Task<bool> HasActiveAssignment(Guid shipId, Regime regime, Guid? verifierId) =>
        db.VerifierAssignments.AnyAsync(a => a.ShipId == shipId && a.Regime == regime
            && (verifierId == null || a.VerifierId == verifierId || a.Verifier.ParentOrganizationId == verifierId)
            && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today));

    // Report creation and deletion of a source annual record use the same transaction lock.
    internal static Task<int> LockShipForReportChangesAsync(MrvTrDbContext db, Guid shipId, CancellationToken token) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT 1 FROM "Ships" WHERE "Id" = {shipId} FOR UPDATE
            """, token);

    private static EmissionReportEvent Event(EmissionReport r, EmissionReportStatus from, EmissionReportStatus to,
        ErTrigger trigger, string step, Organization actor, ApplicationUser user, bool rejected, string? note) =>
        ReportTransitionService.Event(r, from, to, trigger, step, actor, user, rejected, note);

    private Task<string> SnapshotAsync(EmissionReport r) => reportContent.SnapshotAsync(r);

    /// <summary>Raporun güncel içeriği, sürüm belgesiyle aynı biçimde (resmî PDF çıktısı için).</summary>
    [HttpGet("{id:guid}/document")]
    public async Task<IActionResult> CurrentDocument(Guid id)
    {
        var (_, org, error) = await ActorAsync();
        if (error is not null) return error;
        var report = await Visible(db.EmissionReports, org!).AsNoTracking().FirstOrDefaultAsync(r => r.Id == id);
        return report is null ? NotFound() : Content(await SnapshotAsync(report), "application/json");
    }

    /// <summary>B1: belge sürümünün / geçişin saklanan içeriği (rapor görünürlüğüne bağlı).</summary>
    [HttpGet("{id:guid}/versions/{eventId:guid}")]
    public async Task<IActionResult> VersionSnapshot(Guid id, Guid eventId)
    {
        var (_, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (!await Visible(db.EmissionReports, org!).AnyAsync(r => r.Id == id)) return NotFound();
        var snap = await db.EmissionReportEvents.AsNoTracking()
            .Where(e => e.Id == eventId && e.EmissionReportId == id && !e.Rejected).Select(e => e.Snapshot).FirstOrDefaultAsync();
        return snap is null ? NotFound(new { message = "No stored content for this version." }) : Content(snap, "application/json");
    }

    private Task<(string? reason, decimal? current)> StaleAsync(EmissionReport r, CancellationToken token = default) =>
        reportContent.StaleAsync(r, token);
    private Task<decimal?> AnnualTotalAsync(Guid shipId, Guid companyId, int period, CancellationToken token) =>
        reportContent.AnnualTotalAsync(shipId, companyId, period, token);

    /// <summary>B25: şirket, Taslak / Düzeltme istendi durumundaki raporun toplamını güncel veriden yeniden hesaplatır.</summary>
    [HttpPost("{id:guid}/recalculate")]
    public async Task<IActionResult> Recalculate(Guid id, CancellationToken token)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Forbid();
        var report = await db.EmissionReports.FirstOrDefaultAsync(r => r.Id == id && r.CompanyId == org.Id, token);
        if (report is null) return NotFound();
        if (!report.IsEditable) return Conflict(new { message = "Only a report in Draft or Under Revision status can be recalculated." });
        var (reason, current) = await StaleAsync(report, token);
        if (current is null)
            return Conflict(new { message = reason ?? "The report total could not be recalculated." });
        report.Total = current.Value;
        report.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(token);
        return Ok(await DetailAsync(report.Id, user, org));
    }

    // ===================== S1: Oluşturma =====================
    /// <summary>S1 — yeni ER (Taslak, revizyon 1). Total dönemin sefer hesap kayıtlarından türetilir (M3).</summary>
    [HttpPost]
    public async Task<IActionResult> Create(CreateReportRequest req, CancellationToken token)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Forbid();
        // B6: tanımsız rejim ya da dönemsiz / anlamsız dönemle rapor açılmaz (EU MRV raporlaması 2018'de başladı)
        if (!Enum.IsDefined(req.Regime))
            return UnprocessableEntity(new { message = "Unknown regime." });
        if (req.Period < 2018 || req.Period > Today.Year)
            return UnprocessableEntity(new { message = "The reporting period must be between 2018 and the current year." });

        var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .FirstOrDefaultAsync(rp => rp.Ship.Imo == req.Imo && rp.CompanyId == org.Id && rp.Scope == LegalScopes.Of(req.Regime)
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (period is null) return NotFound(new { message = "You have no active responsibility for this ship." });

        if (req.FromAnnual && req.Regime != Regime.Mrv)
            return UnprocessableEntity(new { message = "Only an MRV report can be created from the annual record." });

        // FuelEU raporu (THETIS "FuelEU Report particulars"): dönem 2025'ten itibaren; kısmi ise From/To dönem içinde
        DateOnly? partialFrom = null, partialTo = null;
        if (req.Regime == Regime.FuelEu)
        {
            if (req.Period < 2025 || req.Period > Today.Year)
                return UnprocessableEntity(new { message = "FuelEU reporting period must be between 2025 and the current year." });
            if (req.PartialFrom is not null || req.PartialTo is not null)
            {
                if (req.PartialFrom is not { } f || req.PartialTo is not { } t)
                    return UnprocessableEntity(new { message = "From and To are required for partial reporting." });
                if (f.Year != req.Period || t.Year != req.Period || f > t)
                    return UnprocessableEntity(new { message = "From and To must be within the reporting period and From must not be after To." });
                if (f != new DateOnly(req.Period, 1, 1) || t != new DateOnly(req.Period, 12, 31)) { partialFrom = f; partialTo = t; }
            }
        }

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        await LockShipForReportChangesAsync(db, period.ShipId, token);

        var duplicate = await db.EmissionReports.AsNoTracking()
            .Where(r => r.ShipId == period.ShipId && r.Regime == req.Regime && r.Period == req.Period)
            .OrderByDescending(r => r.CompanyId == org.Id).ThenBy(r => r.CreatedAt)
            .Select(r => new { r.Id, r.CompanyId }).FirstOrDefaultAsync(token);
        if (duplicate is not null)
            return Conflict(new { message = "A report already exists for this ship, regime and period.",
                reportId = duplicate.CompanyId == org.Id ? (Guid?)duplicate.Id : null });

        decimal total;
        FleetController.AnnualReportFigures? annualFigures = null;
        if (req.FromAnnual)
        {
            var annual = await db.AnnualEmissions.AsNoTracking().SingleOrDefaultAsync(record =>
                record.ShipId == period.ShipId && record.CompanyId == org.Id && record.Period == req.Period, token);
            if (annual is null)
                return UnprocessableEntity(new { message = "Save the annual emissions record of this period before creating the report." });

            annualFigures = FleetController.ReadAnnualReportFigures(annual);
            if (annualFigures.Total is not { } annualTotal)
                return UnprocessableEntity(new { message = "Complete the missing gas values to calculate the annual MRV total." });

            // Şirket değişimi (kısmi raporlama): tam MRV raporu, aynı gemi/dönem için ÖNCEKİ şirketlerin
            // yıllık kayıtlarını da toplar (MRV = tüm dönem). ETS yalnız kendi şirketinin sorumluluğundadır.
            var others = await db.AnnualEmissions.AsNoTracking().Where(record =>
                record.ShipId == period.ShipId && record.CompanyId != org.Id && record.Period == req.Period).ToListAsync(token);
            foreach (var other in others.Select(FleetController.ReadAnnualReportFigures))
            {
                annualTotal += other.Total ?? 0m;
                annualFigures = annualFigures with
                {
                    Total = annualTotal,
                    DistanceNm = annualFigures.DistanceNm + (other.DistanceNm ?? 0m),
                    SeaHours = annualFigures.SeaHours + (other.SeaHours ?? 0m),
                    FuelConsumption = annualFigures.FuelConsumption + other.FuelConsumption,
                    SourceVoyages = annualFigures.SourceVoyages + other.SourceVoyages,
                };
            }
            total = decimal.Round(annualTotal, 6, MidpointRounding.AwayFromZero);
            if (total >= 1_000_000_000_000m)
                return UnprocessableEntity(new { message = "The annual MRV total exceeds the range allowed for a report." });
        }
        else
        {
            // Keep direct report creation from the selected company's voyage calculations.
            var voyageIds = db.Voyages.Where(v => v.ShipId == period.ShipId && v.CompanyId == org.Id).Select(v => v.Id);
            total = await db.CalculationRecords
                .Where(c => voyageIds.Contains(c.VoyageId) && c.Regime == req.Regime && c.Period == req.Period)
                .SumAsync(c => (decimal?)c.Total, token) ?? 0m;
        }

        var report = new EmissionReport
        {
            ShipId = period.ShipId, CompanyId = org.Id, Regime = req.Regime, Period = req.Period,
            PartialFrom = partialFrom, PartialTo = partialTo,
            Revision = 1, Status = EmissionReportStatus.Taslak, Total = total,
        };
        db.EmissionReports.Add(report);
        var created = Event(report, EmissionReportStatus.Taslak, EmissionReportStatus.Taslak,
            ErTrigger.Gonder, "S1", org, user!, false, "Report created (revision 1).");
        created.Trigger = "Olusturuldu";
        db.EmissionReportEvents.Add(created);
        await db.SaveChangesAsync(token);
        var detail = await DetailAsync(report.Id, user, org, annualFigures);
        await transaction.CommitAsync(token);
        return Created($"/api/emission-reports/{report.Id}", detail);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Forbid();

        var reports = db.EmissionReports.Where(r => r.Id == id && r.CompanyId == org.Id);
        var target = await reports.AsNoTracking().SingleOrDefaultAsync(token);
        if (target is null) return NotFound();
        if (!await HasReportResponsibility(target, org.Id)) return Forbid();

        // The conditional delete also protects a draft which is submitted concurrently.
        // THETIS C18: "Company deletes" yalnız Draft ve Under Revision durumlarından
        var deleted = await reports.Where(r => r.Status == EmissionReportStatus.Taslak || r.Status == EmissionReportStatus.DuzeltmeIstendi).ExecuteDeleteAsync(token);
        return deleted != 0 ? NoContent() : Conflict(new { message = "Only an emission report in Draft or Under Revision status can be deleted." });
    }

    /// <summary>
    /// THETIS "Generate FEU RP / ER document version": durumu değiştirmeden belge sürümü olayı ekler (gözlem notuyla).
    /// Raporu veren şirket veya atanmış doğrulayıcı üretebilir.
    /// </summary>
    [HttpPost("{id:guid}/versions")]
    public async Task<IActionResult> GenerateVersion(Guid id, VersionRequest req, CancellationToken token)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (user!.Role == OrgRole.SaltOkuyucu) return Forbid();
        var report = await db.EmissionReports.FirstOrDefaultAsync(r => r.Id == id, token);
        if (report is null) return NotFound();
        var allowed = org!.Type switch
        {
            OrganizationType.Sirket => report.CompanyId == org.Id,
            OrganizationType.Dogrulayici => report.Status != EmissionReportStatus.Taslak && await HasReportAssignment(report, org.Id),
            _ => false,
        };
        if (!allowed) return Forbid();
        var obs = (req.Observations ?? "").Replace("|", "/").Trim();
        if (obs.Length > 400) return UnprocessableEntity(new { message = "Observations must be at most 400 characters." });
        var name = string.IsNullOrWhiteSpace(user.FullName) ? user.UserName : user.FullName;
        var ev = Event(report, report.Status, report.Status, ErTrigger.Gonder, "", org, user, false,
            $"ER document version generated|{name}|{obs}");
        ev.Trigger = "SurumUretildi";
        ev.Snapshot = await SnapshotAsync(report);   // B1: sürümün içeriği saklanır
        db.EmissionReportEvents.Add(ev);
        report.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(token);
        if (report.Regime == Regime.FuelEu) await InvalidateIcbAsync(db, report.Id);
        return Ok(await DetailAsync(report.Id, user, org));
    }

    /// <summary>FuelEU rapor içeriği (yalnız düzenlenebilir raporda, raporu veren şirket). En fazla 4 MB JSON nesnesi.</summary>
    [HttpPut("{id:guid}/content")]
    public async Task<IActionResult> SaveContent(Guid id, [FromBody] System.Text.Json.JsonElement content, CancellationToken token)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Forbid();
        var report = await db.EmissionReports.FirstOrDefaultAsync(r => r.Id == id && r.CompanyId == org.Id, token);
        if (report is null) return NotFound();
        if (!report.IsEditable) return Conflict(new { message = "Only a report in Draft or Under Revision status can be edited." });
        if (content.ValueKind != System.Text.Json.JsonValueKind.Object)
            return UnprocessableEntity(new { message = "Content must be a JSON object." });
        var raw = content.GetRawText();
        if (raw.Length > 4_194_304) return UnprocessableEntity(new { message = "Content is too large." });
        report.ContentJson = raw;
        report.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(token);
        return Ok(new { content = System.Text.Json.Nodes.JsonNode.Parse(raw) });
    }

    [HttpPost("{id:guid}/equipment")]
    public Task<IActionResult> AddEquipment(Guid id, MeasurementEquipmentInput input, CancellationToken token) =>
        ChangeEquipmentAsync(id, null, input, token);

    [HttpPut("{id:guid}/equipment/{equipmentId:guid}")]
    public Task<IActionResult> EditEquipment(Guid id, Guid equipmentId, MeasurementEquipmentInput input, CancellationToken token) =>
        ChangeEquipmentAsync(id, equipmentId, input, token);

    [HttpDelete("{id:guid}/equipment/{equipmentId:guid}")]
    public Task<IActionResult> DeleteEquipment(Guid id, Guid equipmentId, CancellationToken token) =>
        ChangeEquipmentAsync(id, equipmentId, null, token);

    [HttpPost("{id:guid}/sources")]
    public Task<IActionResult> AddSource(Guid id, EmissionSourceInput input, CancellationToken token) =>
        ChangeSourcesAsync(id, null, input, token);

    [HttpPut("{id:guid}/sources/{sourceId:guid}")]
    public Task<IActionResult> EditSource(Guid id, Guid sourceId, EmissionSourceInput input, CancellationToken token) =>
        ChangeSourcesAsync(id, sourceId, input, token);

    [HttpDelete("{id:guid}/sources/{sourceId:guid}")]
    public Task<IActionResult> DeleteSource(Guid id, Guid sourceId, CancellationToken token) =>
        ChangeSourcesAsync(id, sourceId, null, token);

    [HttpPost("{id:guid}/equipment/load-from-mp")]
    public Task<IActionResult> LoadEquipmentFromPlan(Guid id, CancellationToken token) =>
        EditReportTablesAsync(id, report => CopyPlanTablesAsync(report, token), token);

    private async Task<IActionResult> CopyPlanTablesAsync(EmissionReport report, CancellationToken token)
    {
        var planId = await db.MonitoringPlans.AsNoTracking()
            .Where(plan => plan.ShipId == report.ShipId && plan.CompanyId == report.CompanyId &&
                plan.Regime == report.Regime && plan.Status != MonitoringPlanStatus.GuncelligiYitirdi && plan.Status != MonitoringPlanStatus.Silindi)
            .OrderByDescending(plan => plan.Version).ThenByDescending(plan => plan.CreatedAt).ThenBy(plan => plan.Id)
            .Select(plan => (Guid?)plan.Id).FirstOrDefaultAsync(token);
        if (planId is null)
            return UnprocessableEntity(new { message = "No monitoring plan found for this ship and reporting regime." });

        // Plan row edits take an exclusive lock on the same parent row. Read both tables while this lock is held.
        var plan = await db.MonitoringPlans.FromSqlInterpolated($"""
            SELECT * FROM "MonitoringPlans" WHERE "Id" = {planId.Value} FOR SHARE
            """).AsNoTracking().FirstOrDefaultAsync(token);
        if (plan is null || plan.Status == MonitoringPlanStatus.GuncelligiYitirdi)
            return Conflict(new { message = "The monitoring plan changed. Please try loading its tables again." });

        var planEquipment = await db.MeasurementEquipment.AsNoTracking()
            .Where(item => item.MonitoringPlanId == planId).OrderBy(item => item.CreatedAt).ThenBy(item => item.Id)
            .ToListAsync(token);
        var planSources = await db.EmissionSources.AsNoTracking()
            .Where(item => item.MonitoringPlanId == planId).OrderBy(item => item.CreatedAt).ThenBy(item => item.Id)
            .ToListAsync(token);

        var equipment = await ReportEquipmentAsync(report.Id, token);
        if (!equipment.Select(MeasurementEquipmentItem.From).Select(item => item with { Id = Guid.Empty })
            .SequenceEqual(planEquipment.Select(MeasurementEquipmentItem.From).Select(item => item with { Id = Guid.Empty })))
        {
            db.MeasurementEquipment.RemoveRange(equipment);
            equipment = planEquipment.Select((item, index) => new MeasurementEquipment
            {
                EmissionReportId = report.Id, Name = item.Name, AppliedTo = item.AppliedTo,
                TechnicalDescription = item.TechnicalDescription, CreatedAt = item.CreatedAt.AddTicks(index * 10L),
            }).ToList();
            db.MeasurementEquipment.AddRange(equipment);
        }

        var sources = await ReportSourcesAsync(report.Id, token);
        if (!sources.Select(EmissionSourceItem.From).Select(item => item with { Id = Guid.Empty })
            .SequenceEqual(planSources.Select(EmissionSourceItem.From).Select(item => item with { Id = Guid.Empty })))
        {
            db.EmissionSources.RemoveRange(sources);
            sources = planSources.Select((item, index) =>
                item.CopyFor(null, report.Id, item.CreatedAt.AddTicks(index * 10L))).ToList();
            db.EmissionSources.AddRange(sources);
        }

        return Ok(new { items = equipment.Select(MeasurementEquipmentItem.From), added = equipment.Count,
            sources = sources.Select(EmissionSourceItem.From) });
    }

    private Task<List<MeasurementEquipment>> ReportEquipmentAsync(Guid id, CancellationToken token) =>
        db.MeasurementEquipment.Where(item => item.EmissionReportId == id)
            .OrderBy(item => item.CreatedAt).ThenBy(item => item.Id).ToListAsync(token);

    private Task<List<EmissionSource>> ReportSourcesAsync(Guid id, CancellationToken token) =>
        db.EmissionSources.Where(item => item.EmissionReportId == id)
            .OrderBy(item => item.CreatedAt).ThenBy(item => item.Id).ToListAsync(token);

    private Task<IActionResult> ChangeEquipmentAsync(Guid id, Guid? itemId, MeasurementEquipmentInput? input, CancellationToken token) =>
        EditReportTablesAsync(id, async report =>
        {
            var items = await ReportEquipmentAsync(report.Id, token);
            var target = itemId.HasValue ? items.Find(item => item.Id == itemId.Value) : null;
            if (itemId.HasValue && target is null) return NotFound();

            var added = 0;
            if (input is null)
            {
                db.MeasurementEquipment.Remove(target!);
                items.Remove(target!);
            }
            else
            {
                var entry = input.ToEquipment();
                var key = MeasurementEquipmentItem.Key(entry);
                var duplicate = items.Any(item => item != target && MeasurementEquipmentItem.Key(item) == key);
                if (target is not null)
                {
                    if (duplicate) return Conflict(new { message = "This equipment is already in the table." });
                    target.Name = entry.Name;
                    target.AppliedTo = entry.AppliedTo;
                    target.TechnicalDescription = entry.TechnicalDescription;
                }
                else if (!duplicate)
                {
                    entry.EmissionReportId = report.Id;
                    db.MeasurementEquipment.Add(entry);
                    items.Add(entry);
                    added = 1;
                }
            }
            return Ok(new { items = items.Select(MeasurementEquipmentItem.From), added });
        }, token);

    private Task<IActionResult> ChangeSourcesAsync(Guid id, Guid? itemId, EmissionSourceInput? input, CancellationToken token) =>
        EditReportTablesAsync(id, async report =>
        {
            var items = await ReportSourcesAsync(report.Id, token);
            var target = itemId.HasValue ? items.Find(item => item.Id == itemId.Value) : null;
            if (itemId.HasValue && target is null) return NotFound();

            var added = 0;
            if (input is null)
            {
                db.EmissionSources.Remove(target!);
                items.Remove(target!);
            }
            else
            {
                var entry = input.ToSource();
                var key = EmissionSourceItem.Key(entry);
                var duplicate = items.Any(item => item != target && EmissionSourceItem.Key(item) == key);
                if (target is not null)
                {
                    if (duplicate) return Conflict(new { message = "This emission source is already in the table." });
                    input.ApplyTo(target);
                }
                else if (!duplicate)
                {
                    entry.EmissionReportId = report.Id;
                    db.EmissionSources.Add(entry);
                    items.Add(entry);
                    added = 1;
                }
            }
            return Ok(new { items = items.Select(EmissionSourceItem.From), added });
        }, token);

    private async Task<IActionResult> EditReportTablesAsync(Guid id, Func<EmissionReport, Task<IActionResult>> edit, CancellationToken token)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Forbid();

        // Take the same row lock as a report status transition before checking editability.
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var report = await db.EmissionReports.FromSqlInterpolated($"""
            SELECT * FROM "EmissionReports" WHERE "Id" = {id} AND "CompanyId" = {org.Id} FOR UPDATE
            """).FirstOrDefaultAsync(token);
        if (report is null) return NotFound();
        if (!await HasReportResponsibility(report, org.Id)) return Forbid();
        if (!report.IsEditable)
            return Conflict(new { message = "This emission report no longer allows equipment or emission source changes." });

        var result = await edit(report);
        if (result is not OkObjectResult) return result;
        if (db.ChangeTracker.HasChanges())
        {
            report.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(token);
        }
        await transaction.CommitAsync(token);
        return result;
    }

    // ===================== S2–S14: Durum geçişleri =====================
    /// <summary>Rapor durum geçişi — kurallar ReportTransitionService'te; burada yalnız HTTP çevirisi.</summary>
    [HttpPost("{id:guid}/transition")]
    public async Task<IActionResult> Transition(Guid id, TransitionRequest req)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        var result = await transitions.TransitionAsync(actor, id, req.Trigger, req.Note);
        return await result.ToHttpAsync(this, async report => Ok(await DetailAsync(report.Id, user!, org!)));
    }

    // ===================== Görüntüleme (rol-süzülü) =====================
    [HttpGet]
    public async Task<IActionResult> List()
    {
        var (_, org, error) = await ActorAsync();
        if (error is not null) return error;

        var plans = await Visible(db.EmissionReports.Include(r => r.Ship), org!)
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
        var today = TurkeyTime.Today;
        // H41: son revizyon açılış anı (DoC bundan önce üretildiyse geçersiz)
        var revisedAt = (await db.EmissionReportEvents.AsNoTracking()
                .Where(e => reportIds.Contains(e.EmissionReportId) && !e.Rejected && RevisionTriggers.Contains(e.Trigger))
                .GroupBy(e => e.EmissionReportId).Select(g => new { g.Key, at = g.Max(e => e.At) }).ToListAsync())
            .ToDictionary(x => x.Key, x => x.at);
        var reports = plans.Select(p =>
        {
            var record = p.regime == nameof(Regime.Mrv)
                ? annual.FirstOrDefault(a => a.ShipId == p.ShipId && a.CompanyId == p.CompanyId && a.Period == p.Period) : null;
            var range = record is null ? ((DateOnly, DateOnly, bool)?)null : FleetController.ReadAnnualRange(record);
            var partial = range is { Item3: true };
            var status = Enum.Parse<EmissionReportStatus>(p.status);
            lastVr.TryGetValue(p.Id, out var vr);
            var vrCurrent = vr is not null && VerifiedStatuses.Contains(status)
                && !(revisedAt.TryGetValue(p.Id, out var rev) && rev > vr.CreatedAt);
            return new
            {
                p.Id, p.imo, p.shipName, p.regime, p.Period, p.Revision, p.status, p.Total, p.UpdatedAt,
                partialFrom = partial ? range!.Value.Item1 : p.PartialFrom,
                partialTo = partial ? range!.Value.Item2 : p.PartialTo,
                // H41: VR yalnız raporun güncel doğrulamasına aitse durumunu taşır; Not Compliant / revizyon sonrası
                // durum rapordan türetilir ve eski DoC tarihleri gösterilmez
                vrStatus = vrCurrent ? vr!.Status.ToString() : vr is null ? null : VerificationReport.StatusFor(status).ToString(),
                vrVersion = vr?.Version,
                docStatus = DocStatusFor(vr, vrCurrent, today),
                docIssueDate = vrCurrent && vr!.Status == VerificationReportStatus.Satisfactory ? vr.DocIssueDate : null,
                docExpiryDate = vrCurrent && vr!.Status == VerificationReportStatus.Satisfactory ? vr.DocExpiryDate : null,
            };
        }).ToList();
        return Ok(new { count = reports.Count, reports });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (!await Visible(db.EmissionReports, org!).AnyAsync(r => r.Id == id)) return NotFound();
        var detail = await DetailAsync(id, user!, org!);
        return detail is not null ? Ok(detail) : NotFound();
    }

    private IQueryable<EmissionReport> Visible(IQueryable<EmissionReport> q, Organization org) => access.Visible(q, org, flagScope);

    private async Task<object?> DetailAsync(Guid id, ApplicationUser user, Organization actor,
        FleetController.AnnualReportFigures? annualFigures = null)
    {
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
                var figures = FleetController.ReadAnnualReportFigures(annual);
                if (figures.Total is { } total && decimal.Round(total, 6, MidpointRounding.AwayFromZero) == r.Total)
                    annualFigures = figures;
            }
        }

        var voyageIds = db.Voyages.Where(v => v.ShipId == r.ShipId && v.CompanyId == r.CompanyId).Select(v => v.Id);
        var sourceVoyages = annualFigures?.SourceVoyages ?? await db.CalculationRecords
            .CountAsync(c => voyageIds.Contains(c.VoyageId) && c.Regime == r.Regime && c.Period == r.Period);
        var verifier = await db.VerifierAssignments.AsNoTracking()
            .Where(a => a.ShipId == r.ShipId && a.Regime == r.Regime &&
                a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today))
            .OrderByDescending(a => a.StartDate).ThenBy(a => a.Id)
            .Select(a => a.Verifier.Name).FirstOrDefaultAsync();
        var canEditEquipment = r.IsEditable && actor.Type == OrganizationType.Sirket &&
            r.CompanyId == actor.Id && user.Role != OrgRole.SaltOkuyucu &&
            await HasReportResponsibility(r, actor.Id);
        var canDelete = canEditEquipment && (r.Status == EmissionReportStatus.Taslak || r.Status == EmissionReportStatus.DuzeltmeIstendi);
        var equipment = await db.MeasurementEquipment.AsNoTracking()
            .Where(item => item.EmissionReportId == id).OrderBy(item => item.CreatedAt).ThenBy(item => item.Id)
            .Select(item => new MeasurementEquipmentItem(item.Id, item.Name, item.AppliedTo, item.TechnicalDescription))
            .ToListAsync();
        var sources = (await db.EmissionSources.AsNoTracking()
            .Where(item => item.EmissionReportId == id).OrderBy(item => item.CreatedAt).ThenBy(item => item.Id)
            .ToListAsync()).Select(EmissionSourceItem.From);
        return new
        {
            r.Id, imo = r.Ship.Imo, shipName = r.Ship.Name, regime = r.Regime.ToString(),
            company = r.Company.Name, verifier, r.Ship.ShipType, r.Ship.Flag, canDelete,
            equipment, sources, canEditEquipment,
            r.Period, r.Revision, status = r.Status.ToString(), r.Total, editable = r.IsEditable,
            stale = r.IsEditable ? (await StaleAsync(r)).reason : null,
            r.PartialFrom, r.PartialTo,
            content = r.ContentJson is null ? null : System.Text.Json.Nodes.JsonNode.Parse(r.ContentJson),
            sourceVoyages,
            distanceNm = annualFigures?.DistanceNm, seaHours = annualFigures?.SeaHours,
            fuelConsumption = annualFigures?.FuelConsumption,
            r.CreatedAt, r.UpdatedAt,
            availableTriggers = EmissionReportWorkflow.TriggersFrom(r.Status)
                .Where(t => EmissionReportWorkflow.ActorFor(t) == actor.Type)
                .Where(t => actor.Type != OrganizationType.YetkiliIdare || string.IsNullOrWhiteSpace(actor.Country))
                .Where(t => t != ErTrigger.EkBilgiYanitla || InfoRequestOpen(r.Events))
                .Select(t => t.ToString()),
            infoRequestOpen = InfoRequestOpen(r.Events),
            events = r.Events.OrderBy(e => e.At).Select(e => new
            {
                e.Id, hasSnapshot = e.Snapshot != null,
                from = e.FromStatus.ToString(), to = e.ToStatus.ToString(), e.Trigger, e.StepCode, e.RevisionAfter,
                actorOrgType = e.ActorOrgType.ToString(), e.ActorOrgName, e.Rejected, e.Note, e.At,
            }),
        };
    }
}
