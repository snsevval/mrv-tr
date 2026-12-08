using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Annual;
using MrvTr.Application.Common;
using MrvTr.Domain;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Reports;

public sealed record CreateReportCommand(string Imo, Regime Regime, int Period, bool FromAnnual = false,
    DateOnly? PartialFrom = null, DateOnly? PartialTo = null);

/// <summary>Oluşturulan rapor ve (yıllık kayıttan oluşturulduysa) dayandığı göstergeler.</summary>
public sealed record CreatedReport(EmissionReport Report, AnnualReportFigures? AnnualFigures);

/// <summary>Emisyon raporunu değiştiren işlemler (durum geçişi hariç: ReportTransitionService).</summary>
public sealed class ReportCommands(MrvTrDbContext db, ReportAccess access, ReportContent content, AuditContext audit)
{
    private static DateOnly Today => TurkeyTime.Today;

    /// <summary>Yalnız şirket kullanıcısı (salt okuyucu değil) raporu değiştirir.</summary>
    private static bool IsCompanyWriter(Actor actor) => actor.OrganizationType == OrganizationType.Sirket && !actor.IsReadOnly;

    /// <summary>S1 — yeni ER (Taslak, revizyon 1). Total dönemin sefer hesap kayıtlarından ya da yıllık kayıttan türetilir (M3).</summary>
    public async Task<Result<CreatedReport>> CreateAsync(Actor actor, CreateReportCommand req, CancellationToken token)
    {
        if (!IsCompanyWriter(actor)) return Error.Forbidden();
        var org = actor.Organization;
        // B6: tanımsız rejim ya da dönemsiz / anlamsız dönemle rapor açılmaz (EU MRV raporlaması 2018'de başladı)
        if (!Enum.IsDefined(req.Regime)) return Error.Invalid("Unknown regime.");
        if (req.Period < 2018 || req.Period > Today.Year)
            return Error.Invalid("The reporting period must be between 2018 and the current year.");

        var today = Today;
        var scope = LegalScopes.Of(req.Regime);
        var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .FirstOrDefaultAsync(rp => rp.Ship.Imo == req.Imo && rp.CompanyId == org.Id && rp.Scope == scope
                && rp.StartDate <= today && (rp.EndDate == null || rp.EndDate > today), token);
        if (period is null) return Error.NotFound("You have no active responsibility for this ship.");

        if (req.FromAnnual && req.Regime != Regime.Mrv)
            return Error.Invalid("Only an MRV report can be created from the annual record.");

        // FuelEU raporu (THETIS "FuelEU Report particulars"): dönem 2025'ten itibaren; kısmi ise From/To dönem içinde
        DateOnly? partialFrom = null, partialTo = null;
        if (req.Regime == Regime.FuelEu)
        {
            if (req.Period < 2025 || req.Period > Today.Year)
                return Error.Invalid("FuelEU reporting period must be between 2025 and the current year.");
            if (req.PartialFrom is not null || req.PartialTo is not null)
            {
                if (req.PartialFrom is not { } f || req.PartialTo is not { } t)
                    return Error.Invalid("From and To are required for partial reporting.");
                if (f.Year != req.Period || t.Year != req.Period || f > t)
                    return Error.Invalid("From and To must be within the reporting period and From must not be after To.");
                if (f != new DateOnly(req.Period, 1, 1) || t != new DateOnly(req.Period, 12, 31)) { partialFrom = f; partialTo = t; }
            }
        }

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        await ReportAccess.LockShipForReportChangesAsync(db, period.ShipId, token);

        var duplicate = await db.EmissionReports.AsNoTracking()
            .Where(r => r.ShipId == period.ShipId && r.Regime == req.Regime && r.Period == req.Period)
            .OrderByDescending(r => r.CompanyId == org.Id).ThenBy(r => r.CreatedAt)
            .Select(r => new { r.Id, r.CompanyId }).FirstOrDefaultAsync(token);
        if (duplicate is not null)
            return new Error(ErrorKind.Conflict, "A report already exists for this ship, regime and period.", Code: ErrorCodes.DuplicateReport,
                Extra: new Dictionary<string, object?> { ["reportId"] = duplicate.CompanyId == org.Id ? duplicate.Id : null });

        decimal total;
        AnnualReportFigures? annualFigures = null;
        if (req.FromAnnual)
        {
            var annual = await db.AnnualEmissions.AsNoTracking().SingleOrDefaultAsync(record =>
                record.ShipId == period.ShipId && record.CompanyId == org.Id && record.Period == req.Period, token);
            if (annual is null)
                return Error.Invalid("Save the annual emissions record of this period before creating the report.");

            annualFigures = AnnualRecords.ReportFigures(annual);
            if (annualFigures.Total is not { } annualTotal)
                return Error.Invalid("Complete the missing gas values to calculate the annual MRV total.");

            // Şirket değişimi (kısmi raporlama): tam MRV raporu, aynı gemi/dönem için ÖNCEKİ şirketlerin
            // yıllık kayıtlarını da toplar (MRV = tüm dönem). ETS yalnız kendi şirketinin sorumluluğundadır.
            var others = await db.AnnualEmissions.AsNoTracking().Where(record =>
                record.ShipId == period.ShipId && record.CompanyId != org.Id && record.Period == req.Period).ToListAsync(token);
            foreach (var other in others.Select(AnnualRecords.ReportFigures))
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
                return Error.Invalid("The annual MRV total exceeds the range allowed for a report.");
        }
        else
        {
            // Keep direct report creation from the selected company's voyage calculations.
            var voyageIds = db.Voyages.Where(v => v.ShipId == period.ShipId && v.CompanyId == org.Id).Select(v => v.Id);
            total = await db.CalculationRecords
                .Where(c => voyageIds.Contains(c.VoyageId) && c.Regime == req.Regime && c.Period == req.Period && c.IsCurrent)
                .SumAsync(c => (decimal?)c.Total, token) ?? 0m;
        }

        var report = new EmissionReport
        {
            ShipId = period.ShipId, CompanyId = org.Id, Regime = req.Regime, Period = req.Period,
            PartialFrom = partialFrom, PartialTo = partialTo,
            Revision = 1, Status = EmissionReportStatus.Taslak, Total = total,
        };
        db.EmissionReports.Add(report);
        var created = ReportTransitionService.Event(report, EmissionReportStatus.Taslak, EmissionReportStatus.Taslak,
            ErTrigger.Gonder, "S1", org, actor.User, false, "Report created (revision 1).");
        created.Trigger = "Olusturuldu";
        db.EmissionReportEvents.Add(created);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return new CreatedReport(report, annualFigures);
    }

    /// <summary>THETIS C18: şirket yalnız Taslak ve Düzeltme istendi durumundaki raporu siler.</summary>
    public async Task<Result<bool>> DeleteAsync(Actor actor, Guid id, CancellationToken token)
    {
        if (!IsCompanyWriter(actor)) return Error.Forbidden();
        var org = actor.Organization;
        var reports = db.EmissionReports.Where(r => r.Id == id && r.CompanyId == org.Id);
        var target = await reports.AsNoTracking().SingleOrDefaultAsync(token);
        if (target is null) return Error.NotFound();
        if (!await access.HasReportResponsibility(target, org.Id)) return Error.Forbidden();

        // The conditional delete also protects a draft which is submitted concurrently.
        var deleted = await reports.Where(r => r.Status == EmissionReportStatus.Taslak || r.Status == EmissionReportStatus.DuzeltmeIstendi)
            .ExecuteDeleteAsync(token);
        if (deleted == 0) return Error.Conflict("Only an emission report in Draft or Under Revision status can be deleted.", ErrorCodes.RecordLocked);
        // Toplu silme değişiklik izleyicisinden geçmez: denetim izine açıkça yazılır
        db.AuditEntries.Add(new AuditEntry
        {
            UserId = audit.UserId ?? actor.UserId, RequestId = audit.RequestId, EntityType = nameof(EmissionReport), EntityId = target.Id.ToString(),
            Action = "Deleted", Changes = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["ShipId"] = new { old = target.ShipId }, ["Regime"] = new { old = target.Regime.ToString() }, ["Period"] = new { old = target.Period },
                ["Status"] = new { old = target.Status.ToString() }, ["Revision"] = new { old = target.Revision }, ["Total"] = new { old = target.Total },
            }),
        });
        await db.SaveChangesAsync(token);
        return true;
    }

    /// <summary>B25: şirket, Taslak / Düzeltme istendi durumundaki raporun toplamını güncel veriden yeniden hesaplatır.</summary>
    public async Task<Result<EmissionReport>> RecalculateAsync(Actor actor, Guid id, CancellationToken token)
    {
        if (!IsCompanyWriter(actor)) return Error.Forbidden();
        var report = await db.EmissionReports.FirstOrDefaultAsync(r => r.Id == id && r.CompanyId == actor.Organization.Id, token);
        if (report is null) return Error.NotFound();
        if (!report.IsEditable) return Error.Conflict("Only a report in Draft or Under Revision status can be recalculated.", ErrorCodes.RecordLocked);
        var (reason, current) = await content.StaleAsync(report, token);
        if (current is null) return Error.Conflict(reason ?? "The report total could not be recalculated.");
        report.Total = current.Value;
        report.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(token);
        return report;
    }

    /// <summary>FuelEU rapor içeriği (yalnız düzenlenebilir raporda, raporu veren şirket). En fazla 4 MB JSON nesnesi.</summary>
    public async Task<Result<JsonNode?>> SaveContentAsync(Actor actor, Guid id, JsonElement value, CancellationToken token)
    {
        if (!IsCompanyWriter(actor)) return Error.Forbidden();
        var report = await db.EmissionReports.FirstOrDefaultAsync(r => r.Id == id && r.CompanyId == actor.Organization.Id, token);
        if (report is null) return Error.NotFound();
        if (!report.IsEditable) return Error.Conflict("Only a report in Draft or Under Revision status can be edited.", ErrorCodes.RecordLocked);
        if (value.ValueKind != JsonValueKind.Object) return Error.Invalid("Content must be a JSON object.");
        var raw = value.GetRawText();
        if (raw.Length > 4_194_304) return Error.Invalid("Content is too large.");
        report.ContentJson = raw;
        report.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(token);
        return JsonNode.Parse(raw);
    }

    /// <summary>
    /// THETIS "Generate FEU RP / ER document version": durumu değiştirmeden belge sürümü olayı ekler (gözlem notuyla).
    /// Raporu veren şirket veya atanmış doğrulayıcı üretebilir.
    /// </summary>
    public async Task<Result<EmissionReport>> GenerateVersionAsync(Actor actor, Guid id, string? observations, CancellationToken token)
    {
        if (actor.IsReadOnly) return Error.Forbidden();
        var org = actor.Organization;
        var report = await db.EmissionReports.FirstOrDefaultAsync(r => r.Id == id, token);
        if (report is null) return Error.NotFound();
        var allowed = org.Type switch
        {
            OrganizationType.Sirket => report.CompanyId == org.Id,
            OrganizationType.Dogrulayici => report.Status != EmissionReportStatus.Taslak && await access.HasReportAssignment(report, org.Id),
            _ => false,
        };
        if (!allowed) return Error.Forbidden();
        var obs = (observations ?? "").Replace("|", "/").Trim();
        if (obs.Length > 400) return Error.Invalid("Observations must be at most 400 characters.");
        var user = actor.User;
        var name = string.IsNullOrWhiteSpace(user.FullName) ? user.UserName : user.FullName;
        var ev = ReportTransitionService.Event(report, report.Status, report.Status, ErTrigger.Gonder, "", org, user, false,
            $"ER document version generated|{name}|{obs}");
        ev.Trigger = "SurumUretildi";
        ev.Snapshot = await content.SnapshotAsync(report);   // B1: sürümün içeriği saklanır
        db.EmissionReportEvents.Add(ev);
        report.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(token);
        if (report.Regime == Regime.FuelEu) await ReportAccess.InvalidateIcbAsync(db, report.Id);
        return report;
    }
}
