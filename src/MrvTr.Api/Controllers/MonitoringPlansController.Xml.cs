using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Api.MonitoringPlanXml;
using MrvTr.Domain;
using MrvTr.Domain.Monitoring;

namespace MrvTr.Api.Controllers;

/// <summary>
/// THETIS C16 "Upload MP through XML" (My Fleet › Upload data in bulk › Monitoring Plan):
/// Validate file → "Data upload validation" (sayaçlar + log; hata varsa Submit file kapalı) → Submit file →
/// "Data upload results". Planlar dosyadakiyle TAMAMEN değişir (plan yoksa taslak açılır). Doğrulayıcıya gönderim otomatik değil.
/// </summary>
public partial class MonitoringPlansController
{
    public record XmlUploadRequest(string? FileName, string? Content, Regime Regime = Regime.Mrv, bool Submit = false);

    [HttpPost("xml")]
    [RequestSizeLimit(12_000_000)]
    public async Task<IActionResult> UploadXml(XmlUploadRequest req)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Forbid();
        if (req.Regime is not (Regime.Mrv or Regime.FuelEu)) return BadRequest(new { message = "Unsupported regime." });
        var fileName = Path.GetFileName(req.FileName ?? "upload.xml");
        if (string.IsNullOrWhiteSpace(req.Content)) return UnprocessableEntity(new { message = "The selected file is empty." });
        if (req.Content.Length > MpXmlParser.MaxChars) return UnprocessableEntity(new { message = "The file is too large." });

        var (plans, log) = MpXmlParser.Parse(req.Content);

        // My Fleet kontrolleri: gemi filoda mı, MP açılabilir mi, mevcut plan güncellenebilir mi
        var targets = new Dictionary<int, (Ship Ship, MonitoringPlan? Plan)>();
        var seen = new HashSet<string>();
        var withPlan = new HashSet<int>();   // H65: atılan planlar yeni / mevcut diye ayrı sayılır
        int found = 0, notFound = 0;
        foreach (var p in plans.Where(p => p.Imo.Length == 7))
        {
            void Err(string m) { p.HasErrors = true; log.Add(new("ERROR", p.Imo, p.Line, $"{p.Imo}: {m}")); }
            if (!seen.Add(p.Imo)) { Err("Ship is included more than once in the file"); continue; }
            var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship).AsNoTracking()
                .FirstOrDefaultAsync(rp => rp.Ship.Imo == p.Imo && rp.CompanyId == org.Id && rp.Scope == LegalScopes.Of(req.Regime)
                    && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
            if (period is null) { notFound++; Err("Ship not found in My Fleet list"); continue; }
            found++;
            var ship = period.Ship;
            if (string.IsNullOrWhiteSpace(ship.Name) || string.IsNullOrWhiteSpace(ship.ShipType) || string.IsNullOrWhiteSpace(ship.Flag))
            { Err("Ship is not eligible for creating a Monitoring Plan (missing mandatory ship particulars)"); continue; }
            var current = await db.MonitoringPlans.AsNoTracking()
                .Where(x => x.ShipId == ship.Id && x.Regime == req.Regime
                    && x.Status != MonitoringPlanStatus.GuncelligiYitirdi && x.Status != MonitoringPlanStatus.Silindi)
                .OrderByDescending(x => x.Version).FirstOrDefaultAsync();
            if (current is not null) withPlan.Add(p.Index);
            if (current is not null && !EquipmentIsEditable(current.Status))
            { Err($"Monitoring Plan with status {StatusEn(current.Status)} cannot be updated"); continue; }
            targets[p.Index] = (ship, current);
        }
        foreach (var p in plans.Where(p => p.Imo.Length != 7)) p.HasErrors = true;

        var ok = plans.Where(p => !p.HasErrors && targets.ContainsKey(p.Index)).ToList();
        var newReady = ok.Count(p => targets[p.Index].Plan is null);
        var existingReady = ok.Count - newReady;
        var discarded = plans.Count - ok.Count;
        var discardedExisting = plans.Count(p => !ok.Contains(p) && withPlan.Contains(p.Index));
        var errors = log.Count(l => l.Level == "ERROR");
        var warnings = log.Count(l => l.Level == "WARNING");

        var submitted = false;
        if (req.Submit && errors == 0 && ok.Count > 0)
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            // Ş4: aynı şirketin eşzamanlı yüklemeleri sırayla işlenir (işlem sonuna kadar tutulan kilit)
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock({0})", BitConverter.ToInt64(org.Id.ToByteArray(), 0));
            foreach (var p in ok)
            {
                var ship = targets[p.Index].Ship;
                // kilit altında yeniden bakılır: bekleyen başka bir yükleme bu gemiye plan açmış olabilir
                var current = await db.MonitoringPlans.AsNoTracking()
                    .Where(x => x.ShipId == ship.Id && x.Regime == req.Regime
                        && x.Status != MonitoringPlanStatus.GuncelligiYitirdi && x.Status != MonitoringPlanStatus.Silindi)
                    .OrderByDescending(x => x.Version).FirstOrDefaultAsync();
                if (current is not null && !EquipmentIsEditable(current.Status)) continue;
                MonitoringPlan target;
                var note = $"Uploaded through XML file {fileName}.";
                if (current is null)
                {
                    var lastVersion = await db.MonitoringPlans.Where(x => x.ShipId == ship.Id && x.Regime == req.Regime)
                        .Select(x => (int?)x.Version).MaxAsync() ?? 0;
                    target = new MonitoringPlan { ShipId = ship.Id, CompanyId = org.Id, Regime = req.Regime, Version = lastVersion + 1, Status = MonitoringPlanStatus.Taslak };
                    db.MonitoringPlans.Add(target);
                    db.MonitoringPlanEvents.Add(Event(target, MonitoringPlanStatus.Taslak, MonitoringPlanStatus.Taslak, "Olusturuldu", org, user, false, note));
                }
                else
                {
                    target = (await db.MonitoringPlans.FindAsync(current.Id))!;
                    // B3: üzerine yazmadan önce mevcut içerik bir belge sürümü olarak saklanır (MP revision'dan görülebilir / klonlanabilir)
                    await AddDocumentVersionAsync(target, org, user, $"Automatic version before XML upload ({fileName}).");
                    db.MonitoringPlanEvents.Add(Event(target, target.Status, target.Status, "XmlYuklendi", org, user, false, note));
                    db.MeasurementEquipment.RemoveRange(await db.MeasurementEquipment.Where(x => x.MonitoringPlanId == target.Id).ToListAsync());
                    db.EmissionSources.RemoveRange(await db.EmissionSources.Where(x => x.MonitoringPlanId == target.Id).ToListAsync());
                }
                // planın TÜM içeriği dosyadakiyle değişir (önceki içerik belge sürümlerinde kalır)
                target.SectionsJson = p.Sections.ToJsonString();
                if (p.CreationDate is DateOnly created) target.CreationDate = created;
                target.UpdatedAt = DateTime.UtcNow;
                foreach (var eq in p.Equipment) { eq.MonitoringPlanId = target.Id; db.MeasurementEquipment.Add(eq); }
                foreach (var src in p.Sources) { src.MonitoringPlanId = target.Id; db.EmissionSources.Add(src); }
            }
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            submitted = true;
        }

        return Ok(new
        {
            fileName, plans = plans.Count, shipsFound = found, shipsNotFound = notFound, errors, warnings,
            newReady, discarded, discardedNew = discarded - discardedExisting, discardedExisting, existingReady, submitted,
            uploaded = ok.Where(_ => submitted).Select(p => new { imo = p.Imo, name = targets[p.Index].Ship.Name }),
            log = log.OrderBy(l => l.Level == "ERROR" ? 0 : 1).ThenBy(l => l.Line ?? 0)
                .Select(l => new { l.Level, l.Imo, l.Line, l.Message }),
        });
    }

    private static string StatusEn(MonitoringPlanStatus s) => s switch
    {
        MonitoringPlanStatus.Dogrulayicida => "Submitted to Verifier",
        MonitoringPlanStatus.Degerlendirildi => "Assessed",
        MonitoringPlanStatus.Eskidi => "Outdated",
        MonitoringPlanStatus.IdareyeSunuldu => "Submitted to Administering Authority",
        _ => s.ToString(),
    };
}
