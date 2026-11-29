using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Api.MonitoringPlanXml;
using MrvTr.Domain;
using MrvTr.Domain.Monitoring;

namespace MrvTr.Api.Controllers;

/// <summary>
/// THETIS C16 "Upload MP through XML" (My Fleet › Upload data in bulk › Monitoring Plan):
/// Validate file → özet + log (hata varsa Submit file kapalı) → Submit file → planlar dosyadakiyle TAMAMEN değişir
/// (plan yoksa taslak açılır). Doğrulayıcıya gönderim otomatik değildir.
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

        // Sistem kontrolleri: gemi filoda mı, aynı gemi iki kez mi, mevcut plan üzerine yazılabilir mi
        var targets = new Dictionary<int, (Ship Ship, MonitoringPlan? Plan)>();
        var seen = new HashSet<string>();
        foreach (var p in plans.Where(p => p.Imo.Length == 7))
        {
            void Err(string m) => log.Add(new("ERROR", p.Index, p.Imo, p.Line, m));
            if (!seen.Add(p.Imo)) { Err($"Ship IMO {p.Imo} appears more than once in the file."); continue; }
            var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship).AsNoTracking()
                .FirstOrDefaultAsync(rp => rp.Ship.Imo == p.Imo && rp.CompanyId == org.Id
                    && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
            if (period is null) { Err($"Ship IMO {p.Imo} is not in your fleet."); continue; }
            var ship = period.Ship;
            if (string.IsNullOrWhiteSpace(ship.Name) || string.IsNullOrWhiteSpace(ship.ShipType) || string.IsNullOrWhiteSpace(ship.Flag))
            { Err($"Ship IMO {p.Imo} is not eligible for creating a Monitoring Plan (missing mandatory ship particulars)."); continue; }
            var current = await db.MonitoringPlans.AsNoTracking()
                .Where(x => x.ShipId == ship.Id && x.Regime == req.Regime
                    && x.Status != MonitoringPlanStatus.GuncelligiYitirdi && x.Status != MonitoringPlanStatus.Silindi)
                .OrderByDescending(x => x.Version).FirstOrDefaultAsync();
            if (current is not null && !EquipmentIsEditable(current.Status))
            { Err($"The Monitoring Plan of ship IMO {p.Imo} cannot be overwritten (status {current.Status}); only Draft or Under Revision plans can be overwritten."); continue; }
            if (!string.Equals(p.ShipName, ship.Name, StringComparison.OrdinalIgnoreCase) && p.ShipName.Length > 0)
                log.Add(new("WARNING", p.Index, p.Imo, p.Line, $"Ship name '{p.ShipName}' in the file is not the same as in the system ('{ship.Name}')."));
            targets[p.Index] = (ship, current);
        }

        var errors = log.Count(l => l.Level == "ERROR");
        var warnings = log.Count(l => l.Level == "WARNING");
        var uploaded = new List<object>();
        if (req.Submit && errors == 0 && plans.Count > 0)
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            foreach (var p in plans)
            {
                var (ship, current) = targets[p.Index];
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
                    db.MonitoringPlanEvents.Add(Event(target, target.Status, target.Status, "XmlYuklendi", org, user, false, note));
                    db.MeasurementEquipment.RemoveRange(await db.MeasurementEquipment.Where(x => x.MonitoringPlanId == target.Id).ToListAsync());
                    db.EmissionSources.RemoveRange(await db.EmissionSources.Where(x => x.MonitoringPlanId == target.Id).ToListAsync());
                }
                // planın TÜM içeriği dosyadakiyle değişir (önceki içerik belge sürümlerinde kalır)
                target.SectionsJson = p.Sections.ToJsonString();
                target.UpdatedAt = DateTime.UtcNow;
                foreach (var eq in p.Equipment) { eq.MonitoringPlanId = target.Id; db.MeasurementEquipment.Add(eq); }
                foreach (var src in p.Sources) { src.MonitoringPlanId = target.Id; db.EmissionSources.Add(src); }
                uploaded.Add(new { imo = ship.Imo, name = ship.Name, planId = target.Id });
            }
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            log.Add(new("INFO", null, null, null, $"{uploaded.Count} Monitoring Plan(s) uploaded successfully."));
        }

        return Ok(new
        {
            fileName, plans = plans.Count, errors, warnings, submitted = uploaded.Count > 0, uploaded,
            log = log.OrderBy(l => l.Plan ?? 0).ThenBy(l => l.Line ?? 0),
        });
    }
}
