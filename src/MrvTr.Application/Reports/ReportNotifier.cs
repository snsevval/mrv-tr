using MrvTr.Application.Messaging;
using MrvTr.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Reports;
using MrvTr.Domain;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Reports;

/// <summary>
/// <see cref="IReportNotifier"/> uygulaması: rapor durum değiştirdiğinde ilgili kişilere e-posta ve mesaj panosu.
/// (Sağlamlaştırmanın sonraki adımında outbox ile değiştirilecek.)
/// </summary>
public sealed class ReportNotifier(MrvTrDbContext db, EmailSender mail, MessageBoard board) : IReportNotifier
{
    // ---- H38 / H39: idari işlemler içerikli ve onaylı; karşı tarafa bildirim ----
    private static readonly Dictionary<ErTrigger, EmailSender.L> NotifyTitle = new()
    {
        [ErTrigger.EkBilgiIste] = new("additional information requested by the Administering Authority", "Yetkili İdare ek bilgi istedi"),
        [ErTrigger.KararOncesiDuzeltmeIste] = new("correction requested by the Administering Authority before decision", "Yetkili İdare karar öncesi düzeltme istedi"),
        [ErTrigger.IdariKararVer] = new("administrative decision taken", "idari karar verildi"),
        [ErTrigger.EkBilgiYanitla] = new("the company responded to the additional information request", "şirket ek bilgi talebini yanıtladı"),
        // H33 / H69: doğrulayıcı kararları şirkete bildirilir (iade / olumsuz sonuç gerekçesiyle)
        [ErTrigger.DuzeltmeIste] = new("returned to the company by the verifier", "doğrulayıcı tarafından şirkete iade edildi"),
        [ErTrigger.OlumsuzSonucla] = new("verified as not compliant", "uygun değil olarak doğrulandı"),
        [ErTrigger.Dogrula] = new("verified as satisfactory", "uygun olarak doğrulandı"),
    };

    public async Task ReportTransitionedAsync(EmissionReport report, ErTrigger trigger, string? note)
    {
        var link = $"#private/ereports/{report.Id}";
        // H19: gönderim doğrulayıcının, idareye sunum idarenin panosuna düşer (e-postası yok)
        if (trigger is ErTrigger.Gonder or ErTrigger.IdareyeSun)
        {
            var s = await db.Ships.AsNoTracking().Where(x => x.Id == report.ShipId).Select(x => new { x.Name, x.Imo }).FirstAsync();
            var today = TurkeyTime.Today;
            var users = trigger == ErTrigger.Gonder
                ? await db.Users.Where(u => db.VerifierAssignments.Any(a => a.ShipId == report.ShipId && a.Regime == report.Regime
                        // raporu görebilen doğrulayıcı: bugün atanmış ya da raporun dönemini kapsayan atama (B17 ile aynı kural)
                        && ((a.StartDate <= today && (a.EndDate == null || a.EndDate > today))
                            || (a.StartDate.Year <= report.Period && (a.EndDate == null || a.EndDate.Value.Year > report.Period)))
                        && (u.OrganizationId == a.VerifierId || u.OrganizationId == a.Verifier.ParentOrganizationId))).Select(u => u.Id).ToListAsync()
                : await db.Users.Where(u => db.Organizations.Any(o => o.Id == u.OrganizationId && o.Type == OrganizationType.YetkiliIdare
                        && (o.Country == null || o.Country == ""))).Select(u => u.Id).ToListAsync();
            await board.ToUsersAsync(users, MessageLevel.Info, $"Emission report {s.Name} (IMO {s.Imo}) {report.Period}: "
                + (trigger == ErTrigger.Gonder ? "submitted to the verifier." : "submitted to the Administering Authority."), link);
            return;
        }
        if (!NotifyTitle.TryGetValue(trigger, out var title)) return;
        var ship = await db.Ships.AsNoTracking().Where(s => s.Id == report.ShipId).Select(s => new { s.Name, s.Imo }).FirstAsync();
        // idari işlem → raporun şirketi; şirket yanıtı → idare (ülkesiz Yetkili İdare) kullanıcıları
        var to = trigger == ErTrigger.EkBilgiYanitla
            ? await db.Users.Where(u => u.Email != null && db.Organizations.Any(o => o.Id == u.OrganizationId
                && o.Type == OrganizationType.YetkiliIdare && (o.Country == null || o.Country == ""))).Select(u => u.Email!).ToListAsync()
            : await db.Users.Where(u => u.OrganizationId == report.CompanyId && u.Email != null).Select(u => u.Email!).ToListAsync();
        EmailSender.L subject = new($"[MRV-TR] Emission report {ship.Name} (IMO {ship.Imo}) {report.Period}: {title.En}",
            $"[MRV-TR] Emisyon raporu {ship.Name} (IMO {ship.Imo}) {report.Period}: {title.Tr}");
        // belge sürümü işaretli notta gerekçe üçüncü alandır ("ER document version generated|kullanıcı|gerekçe")
        if (note is not null && note.StartsWith("ER document version generated")) note = note.Split('|').ElementAtOrDefault(2);
        foreach (var email in to.Distinct())
            await mail.SendAsync(email, subject, new EmailSender.L(
                    $"<p>Emission report of {System.Net.WebUtility.HtmlEncode(ship.Name)} (IMO {ship.Imo}) for {report.Period}: "
                    + $"{System.Net.WebUtility.HtmlEncode(title.En)}.</p><p><b>Details:</b> {System.Net.WebUtility.HtmlEncode(note ?? "")}</p>",
                    $"<p>{System.Net.WebUtility.HtmlEncode(ship.Name)} (IMO {ship.Imo}) gemisinin {report.Period} emisyon raporu: "
                    + $"{System.Net.WebUtility.HtmlEncode(title.Tr)}.</p><p><b>Ayrıntılar:</b> {System.Net.WebUtility.HtmlEncode(note ?? "")}</p>")
                + EmailSender.NoReply);
        // H19: aynı kişilerin mesaj panosu
        var level = trigger == ErTrigger.OlumsuzSonucla ? MessageLevel.Error
            : trigger is ErTrigger.DuzeltmeIste or ErTrigger.EkBilgiIste or ErTrigger.KararOncesiDuzeltmeIste ? MessageLevel.Warning : MessageLevel.Info;
        await board.ToEmailsAsync(to, level, $"Emission report {ship.Name} (IMO {ship.Imo}) {report.Period}: {title.En}."
            + (string.IsNullOrWhiteSpace(note) ? "" : $" {note}"), link);
    }
}
