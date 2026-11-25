using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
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
public class EmissionReportsController(MrvTrDbContext db, UserManager<ApplicationUser> userManager) : ControllerBase
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    public record CreateReportRequest(string Imo, Regime Regime, int Period);
    public record TransitionRequest(ErTrigger Trigger, string? Note);

    private async Task<(ApplicationUser? user, Organization? org, IActionResult? error)> ActorAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return (null, null, Unauthorized());
        var org = await db.Organizations.FindAsync(user.OrganizationId);
        if (org is null) return (null, null, Forbid());
        return (user, org, null);
    }

    private Task<bool> HasActiveResponsibility(Guid shipId, Guid companyId) =>
        db.ResponsibilityPeriods.AnyAsync(rp => rp.ShipId == shipId && rp.CompanyId == companyId
            && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));

    private Task<bool> HasActiveAssignment(Guid shipId, Regime regime, Guid? verifierId) =>
        db.VerifierAssignments.AnyAsync(a => a.ShipId == shipId && a.Regime == regime
            && (verifierId == null || a.VerifierId == verifierId)
            && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today));

    private static EmissionReportEvent Event(EmissionReport r, EmissionReportStatus from, EmissionReportStatus to,
        ErTrigger trigger, string step, Organization actor, ApplicationUser user, bool rejected, string? note) => new()
    {
        EmissionReportId = r.Id, FromStatus = from, ToStatus = to, Trigger = trigger.ToString(), StepCode = step,
        RevisionAfter = r.Revision, ActorOrgType = actor.Type, ActorOrgName = actor.Name, ActorUserId = user.Id,
        Rejected = rejected, Note = note,
    };

    // ===================== S1: Oluşturma =====================
    /// <summary>S1 — yeni ER (Taslak, revizyon 1). Total dönemin sefer hesap kayıtlarından türetilir (M3).</summary>
    [HttpPost]
    public async Task<IActionResult> Create(CreateReportRequest req)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Forbid();

        var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .FirstOrDefaultAsync(rp => rp.Ship.Imo == req.Imo && rp.CompanyId == org.Id
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (period is null) return NotFound(new { message = "Bu gemide aktif sorumluluğunuz yok." });

        if (await db.EmissionReports.AnyAsync(r => r.ShipId == period.ShipId && r.Regime == req.Regime && r.Period == req.Period))
            return Conflict(new { message = "Bu gemi/rejim/dönem için rapor zaten var." });

        // Total: dönemdeki ilgili rejim sefer hesap kayıtlarının toplamı (M3 izlenebilir hesap)
        var voyageIds = db.Voyages.Where(v => v.ShipId == period.ShipId).Select(v => v.Id);
        var total = await db.CalculationRecords
            .Where(c => voyageIds.Contains(c.VoyageId) && c.Regime == req.Regime && c.Period == req.Period)
            .SumAsync(c => (decimal?)c.Total) ?? 0m;

        var report = new EmissionReport
        {
            ShipId = period.ShipId, CompanyId = org.Id, Regime = req.Regime, Period = req.Period,
            Revision = 1, Status = EmissionReportStatus.Taslak, Total = total,
        };
        db.EmissionReports.Add(report);
        var created = Event(report, EmissionReportStatus.Taslak, EmissionReportStatus.Taslak,
            ErTrigger.Gonder, "S1", org, user!, false, "Rapor oluşturuldu (revizyon 1).");
        created.Trigger = "Olusturuldu";
        db.EmissionReportEvents.Add(created);
        await db.SaveChangesAsync();
        return Created($"/api/emission-reports/{report.Id}", await DetailAsync(report.Id));
    }

    // ===================== S2–S14: Durum geçişleri =====================
    [HttpPost("{id:guid}/transition")]
    public async Task<IActionResult> Transition(Guid id, TransitionRequest req)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (user!.Role == OrgRole.SaltOkuyucu) return Forbid();

        var report = await db.EmissionReports.Include(r => r.Ship).FirstOrDefaultAsync(r => r.Id == id);
        if (report is null) return NotFound();

        var trigger = req.Trigger;
        var step = EmissionReportWorkflow.StepCode(report.Status, trigger);

        // 1) Aktör yetkisi: doğru kurum türü + geçerli ilişki
        var requiredType = EmissionReportWorkflow.ActorFor(trigger);
        bool authorized = org!.Type == requiredType && requiredType switch
        {
            OrganizationType.Sirket => report.CompanyId == org.Id && await HasActiveResponsibility(report.ShipId, org.Id),
            OrganizationType.Dogrulayici => await HasActiveAssignment(report.ShipId, report.Regime, org.Id),
            OrganizationType.YetkiliIdare => true, // yetki alanı; ilk sürümde idare tek (M6'da yetki alanı daraltılır)
            _ => false,
        };
        if (!authorized)
            return await Reject(report, trigger, step, org, user, StatusCodes.Status403Forbidden,
                "Bu geçiş için yetkiniz yok.", req.Note ?? "Yetkisiz aktör.");

        // 2) Ön koşul: doğrulayıcıya göndermek için o rejimde AKTİF atama şart
        if (trigger == ErTrigger.Gonder && !await HasActiveAssignment(report.ShipId, report.Regime, null))
            return await Reject(report, trigger, step, org, user, StatusCodes.Status409Conflict,
                "Önce bu rejim için yetkili doğrulayıcı atayın.", req.Note ?? "Atanmış doğrulayıcı yok.");

        // 3) Geçiş tabloda tanımlı mı? (listelenmeyen → reddet + kaydet — YG-051)
        if (!EmissionReportWorkflow.TryNext(report.Status, trigger, out var to))
            return await Reject(report, trigger, step, org, user, StatusCodes.Status409Conflict,
                $"'{report.Status}' durumunda '{trigger}' geçişi yapılamaz.", req.Note ?? "Geçersiz durum geçişi.");

        var fromStatus = report.Status;
        report.Status = to;
        if (EmissionReportWorkflow.OpensRevision(trigger)) report.Revision += 1; // n+1 bir kez (YG-052)
        report.UpdatedAt = DateTime.UtcNow;
        db.EmissionReportEvents.Add(Event(report, fromStatus, to, trigger, step, org, user, false, req.Note));
        await db.SaveChangesAsync();
        return Ok(await DetailAsync(report.Id));
    }

    private async Task<IActionResult> Reject(EmissionReport r, ErTrigger trigger, string step, Organization org,
        ApplicationUser user, int status, string message, string note)
    {
        db.EmissionReportEvents.Add(Event(r, r.Status, r.Status, trigger, step, org, user, true, note));
        await db.SaveChangesAsync();
        return StatusCode(status, new { message, recorded = true });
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
                r.Id, imo = r.Ship.Imo, shipName = r.Ship.Name, regime = r.Regime.ToString(),
                r.Period, r.Revision, status = r.Status.ToString(), r.Total, r.UpdatedAt,
            }).ToListAsync();
        return Ok(new { count = plans.Count, reports = plans });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id)
    {
        var (_, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (!await Visible(db.EmissionReports, org!).AnyAsync(r => r.Id == id)) return NotFound();
        return Ok(await DetailAsync(id));
    }

    private IQueryable<EmissionReport> Visible(IQueryable<EmissionReport> q, Organization org)
    {
        switch (org.Type)
        {
            case OrganizationType.Sirket:
                return q.Where(r => r.CompanyId == org.Id);
            case OrganizationType.Dogrulayici:
                var assigned = db.VerifierAssignments.Where(a => a.VerifierId == org.Id
                    && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today));
                return q.Where(r => r.Status != EmissionReportStatus.Taslak
                    && assigned.Any(a => a.ShipId == r.ShipId && a.Regime == r.Regime));
            case OrganizationType.YetkiliIdare:
                return q.Where(r => r.Status == EmissionReportStatus.IdareyeSunuldu
                    || r.Status == EmissionReportStatus.IdariKararVerildi);
            default:
                return q.Where(_ => false);
        }
    }

    private async Task<object> DetailAsync(Guid id)
    {
        var r = await db.EmissionReports.Include(x => x.Ship).Include(x => x.Events).FirstAsync(x => x.Id == id);
        // Raporun toplulaştığı kaynak sefer sayısı (M3 ortak faaliyet kaydı → ER)
        var voyageIds = db.Voyages.Where(v => v.ShipId == r.ShipId).Select(v => v.Id);
        var sourceVoyages = await db.CalculationRecords
            .CountAsync(c => voyageIds.Contains(c.VoyageId) && c.Regime == r.Regime && c.Period == r.Period);
        return new
        {
            r.Id, imo = r.Ship.Imo, shipName = r.Ship.Name, regime = r.Regime.ToString(),
            r.Period, r.Revision, status = r.Status.ToString(), r.Total, editable = r.IsEditable,
            sourceVoyages,
            r.CreatedAt, r.UpdatedAt,
            availableTriggers = EmissionReportWorkflow.TriggersFrom(r.Status).Select(t => t.ToString()),
            events = r.Events.OrderBy(e => e.At).Select(e => new
            {
                from = e.FromStatus.ToString(), to = e.ToStatus.ToString(), e.Trigger, e.StepCode, e.RevisionAfter,
                actorOrgType = e.ActorOrgType.ToString(), e.ActorOrgName, e.Rejected, e.Note, e.At,
            }),
        };
    }
}
