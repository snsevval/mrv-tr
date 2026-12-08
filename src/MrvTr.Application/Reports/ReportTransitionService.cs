using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Common;
using MrvTr.Domain;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Reports;

/// <summary>
/// Emisyon raporu yaşam döngüsü — rapor Tablo 57 / Şekil 26 (S1–S14), YG-049…059. Durum yalnız
/// <see cref="EmissionReportWorkflow"/> üzerinden ilerler. Üç tarafın aynı belge üzerinde farklı yetkiyle
/// çalıştığı akış: şirket gönderir / yeniden düzenler / idareye sunar, doğrulayıcı doğrular, idare karar verir.
/// Listelenmeyen / izinsiz geçiş reddedilir ama olay günlüğüne kaydedilir (YG-051); revizyon (n+1) yalnız yetkili
/// düzeltme geçişlerinde bir kez açılır (YG-052); gönderimde içerik kilitlenir.
/// </summary>
public sealed class ReportTransitionService(MrvTrDbContext db, ReportAccess access, ReportContent content, IReportNotifier notifier)
{
    /// <summary>H38 / H39: idari işlemler ve şirketin yanıtı içerik (gerekçe / yanıt metni) ister.</summary>
    public static readonly ErTrigger[] NoteRequired =
        [ErTrigger.EkBilgiIste, ErTrigger.EkBilgiYanitla, ErTrigger.KararOncesiDuzeltmeIste, ErTrigger.IdariKararVer];

    /// <summary>İdarenin ek bilgi talebi açık mı? (son talep, son yanıttan sonra)</summary>
    public static bool InfoRequestOpen(IEnumerable<EmissionReportEvent> events)
    {
        var ok = events.Where(e => !e.Rejected).ToList();
        var asked = ok.Where(e => e.Trigger == nameof(ErTrigger.EkBilgiIste)).Select(e => (DateTime?)e.At).Max();
        var answered = ok.Where(e => e.Trigger == nameof(ErTrigger.EkBilgiYanitla)).Select(e => (DateTime?)e.At).Max();
        return asked is not null && (answered is null || answered < asked);
    }

    /// <summary>Olay günlüğü kaydı (başarılı ya da reddedilmiş deneme).</summary>
    public static EmissionReportEvent Event(EmissionReport r, EmissionReportStatus from, EmissionReportStatus to,
        ErTrigger trigger, string step, Organization actor, ApplicationUser user, bool rejected, string? note) => new()
    {
        EmissionReportId = r.Id, FromStatus = from, ToStatus = to, Trigger = trigger.ToString(), StepCode = step,
        RevisionAfter = r.Revision, ActorOrgType = actor.Type, ActorOrgName = actor.Name, ActorUserId = user.Id,
        Rejected = rejected, Note = note,
    };

    /// <summary>
    /// Raporu bir sonraki duruma geçirir. Başarıda güncel rapor döner. Reddedilen her deneme (yetkisiz aktör,
    /// akreditasyon, açık bulgu, atama yok, bayat veri, eksik gerekçe, tanımsız geçiş) raporun geçmişine yazılır.
    /// Rapor satırı işlem boyunca kilitlenir: iki kişi aynı anda işlem yapamaz.
    /// </summary>
    public async Task<Result<EmissionReport>> TransitionAsync(Actor actor, Guid reportId, ErTrigger trigger, string? note)
    {
        using var activity = MrvTr.Infrastructure.Telemetry.Source.StartActivity("report.transition");
        activity?.SetTag("report.id", reportId);
        activity?.SetTag("report.trigger", trigger.ToString());
        var result = await TransitionCoreAsync(actor, reportId, trigger, note);
        var outcome = result.IsSuccess ? "done" : result.Error!.Kind.ToString();
        activity?.SetTag("report.outcome", outcome);
        MrvTr.Infrastructure.Telemetry.ReportTransitions.Add(1,
            new KeyValuePair<string, object?>("trigger", trigger.ToString()), new KeyValuePair<string, object?>("outcome", outcome));
        return result;
    }

    private async Task<Result<EmissionReport>> TransitionCoreAsync(Actor actor, Guid reportId, ErTrigger trigger, string? note)
    {
        if (actor.IsReadOnly) return Error.Forbidden();
        var org = actor.Organization;

        await using var transaction = await db.Database.BeginTransactionAsync();
        var report = await db.EmissionReports.FromSqlInterpolated($"""
            SELECT * FROM "EmissionReports" WHERE "Id" = {reportId} FOR UPDATE
            """).FirstOrDefaultAsync();
        if (report is null) return Error.NotFound();
        // H71: aktörün göremediği kayıt yok sayılır — reddedilen deneme o kaydın geçmişine yazılmaz, varlığı da sızmaz
        if (!await access.Visible(db.EmissionReports, actor).AnyAsync(r => r.Id == reportId)) return Error.NotFound();

        var step = EmissionReportWorkflow.StepCode(report.Status, trigger);

        async Task<Result<EmissionReport>> Reject(ErrorKind kind, string message, string recordedNote, string? code = null)
        {
            db.EmissionReportEvents.Add(Event(report, report.Status, report.Status, trigger, step, org, actor.User, true, recordedNote));
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return new Error(kind, message, Recorded: true, Code: code);
        }

        // 1) Aktör yetkisi: doğru kurum türü + geçerli ilişki
        var requiredType = EmissionReportWorkflow.ActorFor(trigger);
        bool authorized = org.Type == requiredType && requiredType switch
        {
            OrganizationType.Sirket => report.CompanyId == org.Id && await access.HasReportResponsibility(report, org.Id),
            OrganizationType.Dogrulayici => await access.HasReportAssignment(report, org.Id),
            // Yalnız idare (ülkesiz Yetkili İdare) idari işlem yapar; bayrak devleti raporları yalnız görüntüler
            OrganizationType.YetkiliIdare => string.IsNullOrWhiteSpace(org.Country),
            _ => false,
        };
        if (!authorized)
            return await Reject(ErrorKind.Forbidden, "You are not authorised to perform this action.", note ?? "Unauthorised actor.");
        // kurum içi rol: bağlayıcı adımı hazırlayıcı atamaz (onaylayıcı / kurum yöneticisi)
        if (EmissionReportWorkflow.RequiresApprover(trigger) && !actor.CanApprove)
            return await Reject(ErrorKind.Forbidden, Actor.ApproverRequiredMessage, note ?? "Preparer: approver required.", ErrorCodes.ApproverRequired);

        if (trigger is ErTrigger.Dogrula or ErTrigger.OlumsuzSonucla && !await access.ReportVerifierAccredited(report, org.Id))
            return await Reject(ErrorKind.Forbidden,
                "The emission report can only be verified when the accreditation status is Accredited.", note ?? "Accreditation is not Accredited.");

        // THETIS FuelEU: açık doğrulama bulgusu varken "Verified as Satisfactory" olmaz
        if (trigger == ErTrigger.Dogrula && report.Regime == Regime.FuelEu
            && await db.ReportFindings.AnyAsync(f => f.ReportId == report.Id && f.Status == FindingStatus.Open))
            return await Reject(ErrorKind.Conflict,
                "The FuelEU Report cannot be verified as satisfactory while there are open verification findings.", note ?? "Open findings exist.");

        // 2) Ön koşul: doğrulayıcıya göndermek için o rejimde AKTİF atama şart
        if (trigger == ErTrigger.Gonder && !await access.HasReportAssignment(report, null))
            return await Reject(ErrorKind.Conflict, "Assign an accredited verifier for this regime first.", note ?? "No verifier assigned.");

        // B25: dayandığı veri değişmiş rapor doğrulayıcıya gönderilemez (önce yeniden hesaplanmalı)
        if (trigger == ErTrigger.Gonder && await content.StaleReasonAsync(report) is { } stale)
            return await Reject(ErrorKind.Conflict, stale, note ?? "Report data is out of date.");

        // H38 / H39: idari işlem ve yanıt gerekçe / yanıt metni ister; yanıt yalnız açık talep varken verilir
        if (NoteRequired.Contains(trigger) && string.IsNullOrWhiteSpace(note))
            return await Reject(ErrorKind.Invalid,
                trigger == ErTrigger.EkBilgiYanitla ? "Please enter your response." : "Please enter the reason / content of this action.", "Metin girilmedi.");
        if (trigger == ErTrigger.EkBilgiYanitla
            && !InfoRequestOpen(await db.EmissionReportEvents.AsNoTracking().Where(e => e.EmissionReportId == report.Id).ToListAsync()))
            return await Reject(ErrorKind.Conflict, "There is no open request for additional information.", note ?? "No open request.");

        // 3) Geçiş tabloda tanımlı mı? (listelenmeyen → reddet + kaydet — YG-051)
        if (!EmissionReportWorkflow.TryNext(report.Status, trigger, out var to))
            return await Reject(ErrorKind.Conflict, "This action is not available for a report in its current status.", note ?? "Invalid status change.");

        var fromStatus = report.Status;
        report.Status = to;
        if (EmissionReportWorkflow.OpensRevision(trigger)) report.Revision += 1; // n+1 bir kez (YG-052)
        report.UpdatedAt = DateTime.UtcNow;
        var done = Event(report, fromStatus, to, trigger, step, org, actor.User, false, note);
        done.Snapshot = await content.SnapshotAsync(report);   // B1: doğrulanan / sunulan içerik sonraki revizyonda kaybolmaz
        db.EmissionReportEvents.Add(done);
        await db.SaveChangesAsync();
        if (report.Regime == Regime.FuelEu) await ReportAccess.InvalidateIcbAsync(db, report.Id);   // THETIS: FEU raporunda işlem → ICB Invalid
        await transaction.CommitAsync();

        await notifier.ReportTransitionedAsync(report, trigger, note);
        return report;
    }
}
