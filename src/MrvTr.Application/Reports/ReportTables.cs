using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Common;
using MrvTr.Application.Sources;
using MrvTr.Domain;
using MrvTr.Domain.Monitoring;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Reports;

public sealed record EquipmentTable(IEnumerable<MeasurementEquipmentItem> Items, int Added);
public sealed record SourceTable(IEnumerable<EmissionSourceItem> Items, int Added);
public sealed record PlanTables(IEnumerable<MeasurementEquipmentItem> Items, int Added, IEnumerable<EmissionSourceItem> Sources);

/// <summary>Emisyon raporunun ölçüm ekipmanı ve emisyon kaynağı tabloları (yalnız düzenlenebilir raporda, raporu veren şirket).</summary>
public sealed class ReportTables(MrvTrDbContext db, ReportAccess access)
{
    /// <summary>Ekle (itemId null), düzenle ya da sil (entry null).</summary>
    public Task<Result<EquipmentTable>> ChangeEquipmentAsync(Actor actor, Guid id, Guid? itemId, MeasurementEquipmentInput? input, CancellationToken token) =>
        EditAsync<EquipmentTable>(actor, id, async report =>
        {
            var items = await EquipmentAsync(report.Id, token);
            var target = itemId.HasValue ? items.Find(item => item.Id == itemId.Value) : null;
            if (itemId.HasValue && target is null) return Error.NotFound();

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
                    if (duplicate) return Error.Conflict("This equipment is already in the table.");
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
            return new EquipmentTable(items.Select(MeasurementEquipmentItem.From).ToList(), added);
        }, token);

    public Task<Result<SourceTable>> ChangeSourcesAsync(Actor actor, Guid id, Guid? itemId, EmissionSourceInput? input, CancellationToken token) =>
        EditAsync<SourceTable>(actor, id, async report =>
        {
            var items = await SourcesAsync(report.Id, token);
            var target = itemId.HasValue ? items.Find(item => item.Id == itemId.Value) : null;
            if (itemId.HasValue && target is null) return Error.NotFound();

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
                    if (duplicate) return Error.Conflict("This emission source is already in the table.");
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
            return new SourceTable(items.Select(EmissionSourceItem.From).ToList(), added);
        }, token);

    /// <summary>"Load table from MP": iki tablo izleme planından kopyalanır (aynıysa dokunulmaz).</summary>
    public Task<Result<PlanTables>> LoadFromPlanAsync(Actor actor, Guid id, CancellationToken token) =>
        EditAsync<PlanTables>(actor, id, async report =>
        {
            var planId = await db.MonitoringPlans.AsNoTracking()
                .Where(plan => plan.ShipId == report.ShipId && plan.CompanyId == report.CompanyId &&
                    plan.Regime == report.Regime && plan.Status != MonitoringPlanStatus.GuncelligiYitirdi && plan.Status != MonitoringPlanStatus.Silindi)
                .OrderByDescending(plan => plan.Version).ThenByDescending(plan => plan.CreatedAt).ThenBy(plan => plan.Id)
                .Select(plan => (Guid?)plan.Id).FirstOrDefaultAsync(token);
            if (planId is null) return Error.Invalid("No monitoring plan found for this ship and reporting regime.");

            // Plan row edits take an exclusive lock on the same parent row. Read both tables while this lock is held.
            var plan = await db.MonitoringPlans.FromSqlInterpolated($"""
                SELECT * FROM "MonitoringPlans" WHERE "Id" = {planId.Value} FOR SHARE
                """).AsNoTracking().FirstOrDefaultAsync(token);
            if (plan is null || plan.Status == MonitoringPlanStatus.GuncelligiYitirdi)
                return Error.Conflict("The monitoring plan changed. Please try loading its tables again.", ErrorCodes.StaleVersion);

            var planEquipment = await db.MeasurementEquipment.AsNoTracking()
                .Where(item => item.MonitoringPlanId == planId).OrderBy(item => item.CreatedAt).ThenBy(item => item.Id)
                .ToListAsync(token);
            var planSources = await db.EmissionSources.AsNoTracking()
                .Where(item => item.MonitoringPlanId == planId).OrderBy(item => item.CreatedAt).ThenBy(item => item.Id)
                .ToListAsync(token);

            var equipment = await EquipmentAsync(report.Id, token);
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

            var sources = await SourcesAsync(report.Id, token);
            if (!sources.Select(EmissionSourceItem.From).Select(item => item with { Id = Guid.Empty })
                .SequenceEqual(planSources.Select(EmissionSourceItem.From).Select(item => item with { Id = Guid.Empty })))
            {
                db.EmissionSources.RemoveRange(sources);
                sources = planSources.Select((item, index) =>
                    item.CopyFor(null, report.Id, item.CreatedAt.AddTicks(index * 10L))).ToList();
                db.EmissionSources.AddRange(sources);
            }

            return new PlanTables(equipment.Select(MeasurementEquipmentItem.From).ToList(), equipment.Count,
                sources.Select(EmissionSourceItem.From).ToList());
        }, token);

    private Task<List<MeasurementEquipment>> EquipmentAsync(Guid id, CancellationToken token) =>
        db.MeasurementEquipment.Where(item => item.EmissionReportId == id)
            .OrderBy(item => item.CreatedAt).ThenBy(item => item.Id).ToListAsync(token);

    private Task<List<EmissionSource>> SourcesAsync(Guid id, CancellationToken token) =>
        db.EmissionSources.Where(item => item.EmissionReportId == id)
            .OrderBy(item => item.CreatedAt).ThenBy(item => item.Id).ToListAsync(token);

    /// <summary>
    /// Tablo değişikliğinin ortak kalıbı: raporu durum geçişiyle AYNI satır kilidiyle kilitle, sahipliği ve düzenlenebilirliği
    /// denetle, değişikliği uygula; başarılıysa kaydet. Kilit sayesinde rapor gönderilirken tablosu değiştirilemez.
    /// </summary>
    private async Task<Result<T>> EditAsync<T>(Actor actor, Guid id, Func<EmissionReport, Task<Result<T>>> edit, CancellationToken token)
    {
        if (actor.OrganizationType != OrganizationType.Sirket || actor.IsReadOnly) return Error.Forbidden();
        var org = actor.Organization;

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var report = await db.EmissionReports.FromSqlInterpolated($"""
            SELECT * FROM "EmissionReports" WHERE "Id" = {id} AND "CompanyId" = {org.Id} FOR UPDATE
            """).FirstOrDefaultAsync(token);
        if (report is null) return Error.NotFound();
        if (!await access.HasReportResponsibility(report, org.Id)) return Error.Forbidden();
        if (!report.IsEditable) return Error.Conflict("This emission report no longer allows equipment or emission source changes.", ErrorCodes.RecordLocked);

        var result = await edit(report);
        if (!result.IsSuccess) return result;
        if (db.ChangeTracker.HasChanges())
        {
            report.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(token);
        }
        await transaction.CommitAsync(token);
        return result;
    }
}
