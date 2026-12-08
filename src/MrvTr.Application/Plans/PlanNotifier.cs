using MrvTr.Application.Messaging;
using MrvTr.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Plans;
using MrvTr.Domain;
using MrvTr.Domain.Monitoring;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Plans;

/// <summary>
/// <see cref="IPlanNotifier"/>: H69 / H33 — plan durum değişikliği karşı tarafa bildirilir (doğrulayıcı kararı + gerekçe şirkete;
/// gönderim doğrulayıcıya). Sağlamlaştırmanın sonraki adımında outbox ile değiştirilecek.
/// </summary>
public sealed class PlanNotifier(MrvTrDbContext db, EmailSender mail, MessageBoard board) : IPlanNotifier
{
    public async Task PlanTransitionedAsync(MonitoringPlan plan, MpTrigger trigger, string? note)
    {
        EmailSender.L? title = trigger switch
        {
            MpTrigger.DogrulayiciyaGonder => new("submitted to the verifier", "doğrulayıcıya gönderildi"),
            MpTrigger.Degerlendir => new("assessed by the verifier", "doğrulayıcı tarafından değerlendirildi"),
            MpTrigger.RevizyonIste => new("returned to the company by the verifier", "doğrulayıcı tarafından şirkete iade edildi"),
            MpTrigger.IdareyeSun => new("submitted to the Administering Authority", "Yetkili İdareye sunuldu"),
            _ => null,
        };
        if (title is null) return;
        var ship = await db.Ships.AsNoTracking().Where(x => x.Id == plan.ShipId).Select(x => new { x.Name, x.Imo }).FirstAsync();
        var today = TurkeyTime.Today;
        List<string> to = trigger == MpTrigger.DogrulayiciyaGonder
            ? await db.Users.Where(u => u.Email != null && db.VerifierAssignments.Any(a => a.ShipId == plan.ShipId && a.Regime == plan.Regime
                    && a.StartDate <= today && (a.EndDate == null || a.EndDate > today)
                    && (u.OrganizationId == a.VerifierId || u.OrganizationId == a.Verifier.ParentOrganizationId)))
                .Select(u => u.Email!).ToListAsync()
            : await db.Users.Where(u => u.OrganizationId == plan.CompanyId && u.Email != null).Select(u => u.Email!).ToListAsync();
        EmailSender.L subject = new($"[MRV-TR] Monitoring plan {ship.Name} (IMO {ship.Imo}): {title.En}",
            $"[MRV-TR] İzleme planı {ship.Name} (IMO {ship.Imo}): {title.Tr}");
        var name = System.Net.WebUtility.HtmlEncode(ship.Name);
        var body = new EmailSender.L($"<p>The monitoring plan of {name} (IMO {ship.Imo}) has been {title.En}.</p>",
                $"<p>{name} (IMO {ship.Imo}) gemisinin izleme planı {title.Tr}.</p>")
            + (string.IsNullOrWhiteSpace(note) ? "" : new EmailSender.L($"<p><b>Comments:</b> {System.Net.WebUtility.HtmlEncode(note)}</p>",
                $"<p><b>Açıklama:</b> {System.Net.WebUtility.HtmlEncode(note)}</p>"))
            + EmailSender.NoReply;
        foreach (var email in to.Distinct())
            await mail.SendAsync(email, subject, body);
        // H19: aynı kişilerin mesaj panosu
        await board.ToEmailsAsync(to, trigger == MpTrigger.RevizyonIste ? MessageLevel.Warning : MessageLevel.Info,
            $"Monitoring plan {ship.Name} (IMO {ship.Imo}): {title.En}." + (string.IsNullOrWhiteSpace(note) ? "" : $" {note}"),
            $"#private/myfleet/ship/{ship.Imo}/{(plan.Regime == Regime.FuelEu ? "feu-mp" : "mrv-mp")}/{plan.Id}/mp-particulars");
    }
}
