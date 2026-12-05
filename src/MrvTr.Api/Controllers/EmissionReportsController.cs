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
public partial class EmissionReportsController(MrvTrDbContext db, UserManager<ApplicationUser> userManager,
    MrvTr.Api.Services.EmailSender mail, MrvTr.Api.Services.MessageBoard board) : ControllerBase
{
    // ---- H38 / H39: idari işlemler içerikli ve onaylı; karşı tarafa bildirim ----
    private static readonly ErTrigger[] NoteRequired =
        [ErTrigger.EkBilgiIste, ErTrigger.EkBilgiYanitla, ErTrigger.KararOncesiDuzeltmeIste, ErTrigger.IdariKararVer];

    /// <summary>İdarenin ek bilgi talebi açık mı? (son talep, son yanıttan sonra)</summary>
    private static bool InfoRequestOpen(IEnumerable<EmissionReportEvent> events)
    {
        var ok = events.Where(e => !e.Rejected).ToList();
        var asked = ok.Where(e => e.Trigger == nameof(ErTrigger.EkBilgiIste)).Select(e => (DateTime?)e.At).Max();
        var answered = ok.Where(e => e.Trigger == nameof(ErTrigger.EkBilgiYanitla)).Select(e => (DateTime?)e.At).Max();
        return asked is not null && (answered is null || answered < asked);
    }

    private static readonly Dictionary<ErTrigger, MrvTr.Api.Services.EmailSender.L> NotifyTitle = new()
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

    private async Task NotifyTransitionAsync(EmissionReport report, ErTrigger trigger, string? note)
    {
        var link = $"#private/ereports/{report.Id}";
        // H19: gönderim doğrulayıcının, idareye sunum idarenin panosuna düşer (e-postası yok)
        if (trigger is ErTrigger.Gonder or ErTrigger.IdareyeSun)
        {
            var s = await db.Ships.AsNoTracking().Where(x => x.Id == report.ShipId).Select(x => new { x.Name, x.Imo }).FirstAsync();
            var today = Today;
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
        MrvTr.Api.Services.EmailSender.L subject = new($"[MRV-TR] Emission report {ship.Name} (IMO {ship.Imo}) {report.Period}: {title.En}",
            $"[MRV-TR] Emisyon raporu {ship.Name} (IMO {ship.Imo}) {report.Period}: {title.Tr}");
        // belge sürümü işaretli notta gerekçe üçüncü alandır ("ER document version generated|kullanıcı|gerekçe")
        if (note is not null && note.StartsWith("ER document version generated")) note = note.Split('|').ElementAtOrDefault(2);
        foreach (var email in to.Distinct())
            await mail.SendAsync(email, subject, new MrvTr.Api.Services.EmailSender.L(
                    $"<p>Emission report of {System.Net.WebUtility.HtmlEncode(ship.Name)} (IMO {ship.Imo}) for {report.Period}: "
                    + $"{System.Net.WebUtility.HtmlEncode(title.En)}.</p><p><b>Details:</b> {System.Net.WebUtility.HtmlEncode(note ?? "")}</p>",
                    $"<p>{System.Net.WebUtility.HtmlEncode(ship.Name)} (IMO {ship.Imo}) gemisinin {report.Period} emisyon raporu: "
                    + $"{System.Net.WebUtility.HtmlEncode(title.Tr)}.</p><p><b>Ayrıntılar:</b> {System.Net.WebUtility.HtmlEncode(note ?? "")}</p>")
                + MrvTr.Api.Services.EmailSender.NoReply);
        // H19: aynı kişilerin mesaj panosu
        var level = trigger == ErTrigger.OlumsuzSonucla ? MessageLevel.Error
            : trigger is ErTrigger.DuzeltmeIste or ErTrigger.EkBilgiIste or ErTrigger.KararOncesiDuzeltmeIste ? MessageLevel.Warning : MessageLevel.Info;
        await board.ToEmailsAsync(to, level, $"Emission report {ship.Name} (IMO {ship.Imo}) {report.Period}: {title.En}."
            + (string.IsNullOrWhiteSpace(note) ? "" : $" {note}"), link);
    }

    private static DateOnly Today => TurkeyTime.Today;

    public record CreateReportRequest(string Imo, Regime Regime, int Period, bool FromAnnual = false,
        DateOnly? PartialFrom = null, DateOnly? PartialTo = null);
    public record TransitionRequest(ErTrigger Trigger, string? Note);
    public record VersionRequest(string? Observations);

    private async Task<(ApplicationUser? user, Organization? org, IActionResult? error)> ActorAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return (null, null, Unauthorized());
        var org = await db.Organizations.FindAsync(user.OrganizationId);
        if (org is null) return (null, null, Forbid());
        flagScope = await FlagScopeAsync(user, org);
        return (user, org, null);
    }

    /// <summary>Bayrak devleti hesabı (ülkesi belli Yetkili İdare): yalnız kendi bayraklarındaki gemiler.
    /// Ülkesiz Yetkili İdare (idare) için null.</summary>
    private string[]? flagScope;
    private async Task<string[]?> FlagScopeAsync(ApplicationUser user, Organization org)
    {
        if (org.Type != OrganizationType.YetkiliIdare || string.IsNullOrWhiteSpace(org.Country)) return null;
        if (!org.IsApproved) return [];   // onaysız / askıdaki bayrak devleti hiçbir gemi görmez (H46)
        var claims = await userManager.GetClaimsAsync(user);
        return ConfigController.UserFlags(org.Country, claims.FirstOrDefault(c => c.Type == ConfigController.FlagsClaim)?.Value,
            claims.Any(c => c.Type == ConfigController.ClaimPrefix + "createdBy"));
    }

    // ---- B17: rapor işlemlerinde yetki raporun DÖNEMİNDEKİ ilişkiye göre (bugüne göre değil) ----
    // Gemiyi bırakan şirket, sorumlu olduğu dönemin (kısmi) raporunu tamamlayabilir; o dönemde atanmış doğrulayıcı doğrulayabilir.
    private static DateOnly ReportFrom(EmissionReport r) => r.PartialFrom ?? new DateOnly(r.Period, 1, 1);
    private static DateOnly ReportTo(EmissionReport r) => r.PartialTo ?? new DateOnly(r.Period, 12, 31);

    private Task<bool> HasReportResponsibility(EmissionReport r, Guid companyId)
    {
        DateOnly from = ReportFrom(r), to = ReportTo(r);
        var scope = LegalScopes.Of(r.Regime);
        var today = Today;   // bugün aktif sorumluluk YA DA raporun dönemiyle çakışan sorumluluk
        return db.ResponsibilityPeriods.AnyAsync(rp => rp.ShipId == r.ShipId && rp.CompanyId == companyId && rp.Scope == scope
            && ((rp.StartDate <= to && (rp.EndDate == null || rp.EndDate > from))
                || (rp.StartDate <= today && (rp.EndDate == null || rp.EndDate > today))));
    }

    private Task<bool> HasReportAssignment(EmissionReport r, Guid? verifierId)
    {
        DateOnly from = ReportFrom(r), to = ReportTo(r);
        return db.VerifierAssignments.AnyAsync(a => a.ShipId == r.ShipId && a.Regime == r.Regime
            && (verifierId == null || a.VerifierId == verifierId || a.Verifier.ParentOrganizationId == verifierId)
            && ((a.StartDate <= to && (a.EndDate == null || a.EndDate > from)) || (a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today))));
    }

    private Task<bool> ReportVerifierAccredited(EmissionReport r, Guid accountId)
    {
        DateOnly from = ReportFrom(r), to = ReportTo(r);
        return db.VerifierAssignments.AnyAsync(a => a.ShipId == r.ShipId && a.Regime == r.Regime
            && (a.VerifierId == accountId || a.Verifier.ParentOrganizationId == accountId)
            && ((a.StartDate <= to && (a.EndDate == null || a.EndDate > from)) || (a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today)))
            && db.VerifierAuthorizations.Any(va => va.VerifierId == a.VerifierId && va.Regime == r.Regime
                && va.Status == VerifierAuthorizationStatus.Yetkili && va.StartDate <= Today && (va.EndDate == null || va.EndDate > Today)));
    }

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
        ErTrigger trigger, string step, Organization actor, ApplicationUser user, bool rejected, string? note) => new()
    {
        EmissionReportId = r.Id, FromStatus = from, ToStatus = to, Trigger = trigger.ToString(), StepCode = step,
        RevisionAfter = r.Revision, ActorOrgType = actor.Type, ActorOrgName = actor.Name, ActorUserId = user.Id,
        Rejected = rejected, Note = note,
    };

    /// <summary>B1: raporun o anki tam içeriği (belge sürümü / durum geçişi anında saklanır, sonradan değişmez).</summary>
    private async Task<string> SnapshotAsync(EmissionReport r)
    {
        var ship = await db.Ships.AsNoTracking().FirstAsync(s => s.Id == r.ShipId);
        var company = await db.Organizations.AsNoTracking().Where(o => o.Id == r.CompanyId).Select(o => o.Name).FirstOrDefaultAsync();
        var equipment = await db.MeasurementEquipment.AsNoTracking()
            .Where(x => x.EmissionReportId == r.Id).OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).ToListAsync();
        var sources = await db.EmissionSources.AsNoTracking()
            .Where(x => x.EmissionReportId == r.Id).OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).ToListAsync();
        // Resmî belge: raporun dayandığı sefer / liman emisyonları ve yıllık göstergeler de sürümle birlikte saklanır
        var voyageIds = db.Voyages.Where(v => v.ShipId == r.ShipId && v.CompanyId == r.CompanyId).Select(v => v.Id);
        var records = await db.CalculationRecords.AsNoTracking()
            .Where(x => voyageIds.Contains(x.VoyageId) && x.Regime == r.Regime && x.Period == r.Period)
            .Select(x => new { x.VoyageId, x.Total }).ToListAsync();
        var ids = records.Select(x => x.VoyageId).Distinct().ToList();
        var voyages = (await db.Voyages.AsNoTracking().Include(v => v.FuelEntries).Where(v => ids.Contains(v.Id)).ToListAsync())
            .OrderBy(v => v.DepartureDate).ThenBy(v => v.DepartureTime)
            .Select(v => new
            {
                v.DeparturePort, v.ArrivalPort, departure = v.DepartureDate, v.DepartureTime, arrival = v.ArrivalDate, v.ArrivalTime,
                category = string.Join(", ", v.FuelEntries.Select(f => f.Category).Distinct()),
                fuel = string.Join(", ", v.FuelEntries.Select(f => $"{f.FuelKey} {f.Mass.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)} t")),
                v.DistanceNm, co2eq = records.Where(x => x.VoyageId == v.Id).Sum(x => x.Total),
            }).ToList();
        var annual = r.Regime == Regime.Mrv ? await db.AnnualEmissions.AsNoTracking()
            .SingleOrDefaultAsync(a => a.ShipId == r.ShipId && a.CompanyId == r.CompanyId && a.Period == r.Period) : null;
        var figures = annual is null ? null : FleetController.ReadAnnualReportFigures(annual);
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            capturedAt = DateTime.UtcNow, status = r.Status.ToString(), r.Revision, regime = r.Regime.ToString(), r.Period, r.Total,
            r.PartialFrom, r.PartialTo,
            ship = new { ship.Imo, ship.Name, ship.Flag, ship.ShipType }, company,
            content = r.ContentJson is null ? null : System.Text.Json.Nodes.JsonNode.Parse(r.ContentJson),
            equipment = equipment.Select(x => new { x.Name, x.AppliedTo, x.TechnicalDescription }),
            sources = sources.Select(EmissionSourceItem.From),
            voyages,
            annual = figures is null ? null : new { figures.Total, figures.DistanceNm, figures.SeaHours, figures.FuelConsumption, figures.SourceVoyages },
        }, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
    }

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

    /// <summary>
    /// B25: raporun dayandığı veri, rapor oluşturulduktan sonra değişti mi? Değiştiyse kullanıcıya gösterilecek
    /// açıklama döner (null = güncel). Yıllık kayıttan oluşan MRV raporu: dönemde yıllık kayda girmemiş sefer/liman
    /// kaydı varsa ya da yıllık toplam rapor toplamından farklıysa bayattır. Doğrudan seferlerden oluşan rapor:
    /// hesap kayıtlarının bugünkü toplamı rapor toplamından farklıysa bayattır.
    /// </summary>
    private async Task<(string? reason, decimal? current)> StaleAsync(EmissionReport r, CancellationToken token = default)
    {
        if (r.Regime == Regime.FuelEu) return (null, null);
        var annual = r.Regime == Regime.Mrv ? await db.AnnualEmissions.AsNoTracking().SingleOrDefaultAsync(a =>
            a.ShipId == r.ShipId && a.CompanyId == r.CompanyId && a.Period == r.Period, token) : null;
        if (annual is not null)
        {
            var (from, to, _) = FleetController.ReadAnnualRange(annual);
            var included = FleetController.ReadAnnualSourceIds(annual);
            var fuelKeys = MrvTr.Domain.Emissions.EmissionCalculator.Factors.Keys.ToArray();
            var missing = await db.Voyages.AsNoTracking().AnyAsync(v => v.ShipId == r.ShipId && v.CompanyId == r.CompanyId
                && v.DepartureDate >= from && v.DepartureDate <= to && v.ArrivalDate >= from && v.ArrivalDate <= to
                && v.FuelEntries.Any(f => f.Mass > 0 && fuelKeys.Contains(f.FuelKey)) && !included.Contains(v.Id), token);
            if (missing)
                return ("Voyage or port emissions were added or changed after the annual emissions were saved. "
                    + "Open Annual emissions, run Automatic data filling and save, then recalculate this report.", null);
            var current = await AnnualTotalAsync(r.ShipId, r.CompanyId, r.Period, token);
            if (current is { } c && c != r.Total)
                return ($"The annual emissions changed after this report was created (report total {r.Total:0.##} t, current {c:0.##} t). Recalculate the report.", c);
            return (null, current);
        }
        var voyageIds = db.Voyages.Where(v => v.ShipId == r.ShipId && v.CompanyId == r.CompanyId).Select(v => v.Id);
        var sum = await db.CalculationRecords.Where(x => voyageIds.Contains(x.VoyageId) && x.Regime == r.Regime && x.Period == r.Period)
            .SumAsync(x => (decimal?)x.Total, token) ?? 0m;
        return sum != r.Total
            ? ($"Voyage or port emissions changed after this report was created (report total {r.Total:0.##} t, current {sum:0.##} t). Recalculate the report.", sum)
            : (null, sum);
    }

    /// <summary>Yıllık kayıttan MRV toplamı (önceki şirketlerin aynı dönem kayıtları dahil) — oluşturma ve yeniden hesaplama ortak.</summary>
    private async Task<decimal?> AnnualTotalAsync(Guid shipId, Guid companyId, int period, CancellationToken token)
    {
        var records = await db.AnnualEmissions.AsNoTracking().Where(a => a.ShipId == shipId && a.Period == period).ToListAsync(token);
        var own = records.FirstOrDefault(a => a.CompanyId == companyId);
        if (own is null || FleetController.ReadAnnualReportFigures(own).Total is not { } total) return null;
        total += records.Where(a => a.CompanyId != companyId).Sum(a => FleetController.ReadAnnualReportFigures(a).Total ?? 0m);
        return decimal.Round(total, 6, MidpointRounding.AwayFromZero);
    }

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
    [HttpPost("{id:guid}/transition")]
    public async Task<IActionResult> Transition(Guid id, TransitionRequest req)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (user!.Role == OrgRole.SaltOkuyucu) return Forbid();

        await using var transaction = await db.Database.BeginTransactionAsync();
        var report = await db.EmissionReports.FromSqlInterpolated($"""
            SELECT * FROM "EmissionReports" WHERE "Id" = {id} FOR UPDATE
            """).FirstOrDefaultAsync();
        if (report is null) return NotFound();
        // H71: aktörün göremediği kayıt yok sayılır — reddedilen deneme o kaydın geçmişine yazılmaz, varlığı da sızmaz
        if (!await Visible(db.EmissionReports, org!).AnyAsync(r => r.Id == id)) return NotFound();

        var trigger = req.Trigger;
        var step = EmissionReportWorkflow.StepCode(report.Status, trigger);

        // 1) Aktör yetkisi: doğru kurum türü + geçerli ilişki
        var requiredType = EmissionReportWorkflow.ActorFor(trigger);
        bool authorized = org!.Type == requiredType && requiredType switch
        {
            OrganizationType.Sirket => report.CompanyId == org.Id && await HasReportResponsibility(report, org.Id),
            OrganizationType.Dogrulayici => await HasReportAssignment(report, org.Id),
            // Yalnız idare (ülkesiz Yetkili İdare) idari işlem yapar; bayrak devleti raporları yalnız görüntüler
            OrganizationType.YetkiliIdare => string.IsNullOrWhiteSpace(org.Country),
            _ => false,
        };
        if (!authorized)
            return await RejectAndCommit(StatusCodes.Status403Forbidden, "You are not authorised to perform this action.",
                req.Note ?? "Unauthorised actor.");

        if (trigger is ErTrigger.Dogrula or ErTrigger.OlumsuzSonucla
            && !await ReportVerifierAccredited(report, org.Id))
            return await RejectAndCommit(StatusCodes.Status403Forbidden,
                "The emission report can only be verified when the accreditation status is Accredited.", req.Note ?? "Accreditation is not Accredited.");

        // THETIS FuelEU: açık doğrulama bulgusu varken "Verified as Satisfactory" olmaz
        if (trigger == ErTrigger.Dogrula && report.Regime == Regime.FuelEu
            && await db.ReportFindings.AnyAsync(f => f.ReportId == report.Id && f.Status == FindingStatus.Open))
            return await RejectAndCommit(StatusCodes.Status409Conflict,
                "The FuelEU Report cannot be verified as satisfactory while there are open verification findings.", req.Note ?? "Open findings exist.");

        // 2) Ön koşul: doğrulayıcıya göndermek için o rejimde AKTİF atama şart
        if (trigger == ErTrigger.Gonder && !await HasReportAssignment(report, null))
            return await RejectAndCommit(StatusCodes.Status409Conflict, "Assign an accredited verifier for this regime first.",
                req.Note ?? "No verifier assigned.");

        // B25: dayandığı veri değişmiş rapor doğrulayıcıya gönderilemez (önce yeniden hesaplanmalı)
        if (trigger == ErTrigger.Gonder && (await StaleAsync(report)).reason is { } stale)
            return await RejectAndCommit(StatusCodes.Status409Conflict, stale, req.Note ?? "Report data is out of date.");

        // H38 / H39: idari işlem ve yanıt gerekçe/yanıt metni ister; yanıt yalnız açık talep varken verilir
        if (NoteRequired.Contains(trigger) && string.IsNullOrWhiteSpace(req.Note))
            return await RejectAndCommit(StatusCodes.Status422UnprocessableEntity,
                trigger == ErTrigger.EkBilgiYanitla ? "Please enter your response." : "Please enter the reason / content of this action.", "Metin girilmedi.");
        if (trigger == ErTrigger.EkBilgiYanitla
            && !InfoRequestOpen(await db.EmissionReportEvents.AsNoTracking().Where(e => e.EmissionReportId == report.Id).ToListAsync()))
            return await RejectAndCommit(StatusCodes.Status409Conflict, "There is no open request for additional information.", req.Note ?? "No open request.");

        // 3) Geçiş tabloda tanımlı mı? (listelenmeyen → reddet + kaydet — YG-051)
        if (!EmissionReportWorkflow.TryNext(report.Status, trigger, out var to))
            return await RejectAndCommit(StatusCodes.Status409Conflict, $"This action is not available for a report in its current status.",
                req.Note ?? "Invalid status change.");

        var fromStatus = report.Status;
        report.Status = to;
        if (EmissionReportWorkflow.OpensRevision(trigger)) report.Revision += 1; // n+1 bir kez (YG-052)
        report.UpdatedAt = DateTime.UtcNow;
        var done = Event(report, fromStatus, to, trigger, step, org, user, false, req.Note);
        done.Snapshot = await SnapshotAsync(report);   // B1: doğrulanan / sunulan içerik sonraki revizyonda kaybolmaz
        db.EmissionReportEvents.Add(done);
        await db.SaveChangesAsync();
        if (report.Regime == Regime.FuelEu) await InvalidateIcbAsync(db, report.Id);   // THETIS: FEU raporunda işlem → ICB Invalid
        var detail = await DetailAsync(report.Id, user, org);
        await transaction.CommitAsync();
        await NotifyTransitionAsync(report, trigger, req.Note);
        return Ok(detail);

        async Task<IActionResult> RejectAndCommit(int status, string message, string note)
        {
            var rejected = await Reject(report, trigger, step, org, user, status, message, note);
            await transaction.CommitAsync();
            return rejected;
        }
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

    private IQueryable<EmissionReport> Visible(IQueryable<EmissionReport> q, Organization org)
    {
        switch (org.Type)
        {
            case OrganizationType.Sirket:
                return q.Where(r => r.CompanyId == org.Id);
            case OrganizationType.Dogrulayici:
                // B18: akreditasyonu askıya alınmış / geri çekilmiş doğrulayıcı kurum atandığı gemileri artık görmez
                // (THETIS: Pending akreditasyonla görüntüleme sürer; değerlendirme yalnız Accredited)
                // B17: bugün aktif atama ya da raporun dönem yılını kapsayan atama (gemi bırakılsa da o dönemin raporu doğrulanır)
                var assigned = db.VerifierAssignments.Where(a => (a.VerifierId == org.Id || a.Verifier.ParentOrganizationId == org.Id)
                    && !db.VerifierAccreditations.Any(ac => ac.VerifierId == a.VerifierId && ac.IsActive
                        && (ac.Status == AccreditationStatus.Suspended || ac.Status == AccreditationStatus.Withdrawn)));
                // THETIS: doğrulayıcı taslak raporu da takip edebilir (salt okunur; iş akışı butonları kapalı)
                return q.Where(r => assigned.Any(a => a.ShipId == r.ShipId && a.Regime == r.Regime
                    && ((a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today))
                        || (a.StartDate.Year <= r.Period && (a.EndDate == null || a.EndDate.Value.Year > r.Period
                            || (a.EndDate.Value.Year == r.Period && a.EndDate.Value.DayOfYear > 1))))));
            case OrganizationType.YetkiliIdare:
                if (flagScope is not null)   // bayrak devleti: yalnız kendi bayrağındaki gemiler; doğrulanmış rapor ve sonrası (B20)
                {
                    var flags = flagScope;
                    return q.Where(r => r.Ship.Flag != null && flags.Contains(r.Ship.Flag) && (r.Status == EmissionReportStatus.Dogrulandi
                        || r.Status == EmissionReportStatus.IdareyeSunuldu || r.Status == EmissionReportStatus.IdariKararVerildi));
                }
                return q.Where(r => r.Status == EmissionReportStatus.IdareyeSunuldu
                    || r.Status == EmissionReportStatus.IdariKararVerildi);
            default:
                return q.Where(_ => false);
        }
    }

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
