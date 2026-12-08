using MrvTr.Application.Common;
using MrvTr.Application.Reports;
using MrvTr.Application.Sources;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Domain.Monitoring;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Plans;

/// <summary>
/// İzleme Planı (İP) yaşam döngüsü — rapor Tablo 26, YG-021…027. Durum yalnız
/// <see cref="MonitoringPlanWorkflow"/> üzerinden ilerler; controller durumu elle değiştirmez.
/// Üç değişmez ilke uygulanır:
///  • gönderim ≠ doğrulama ≠ idari görünüm: her tetikleyiciyi yalnız ilgili kurum türü yapar;
///  • erişim = kurum + ilişki (şirket→sorumluluk, doğrulayıcı→atama) + belge durumu;
///  • izinsiz/geçersiz geçiş REDDEDİLİR ama durum-olayı günlüğüne Rejected=true olarak KAYDEDİLİR.
/// </summary>
public sealed partial class MonitoringPlanService(MrvTrDbContext db, ReportAccess access, IPlanNotifier notifier)
{
    private static Result<object> Ok(object value) => Result<object>.Success(value);

    private static DateOnly Today => TurkeyTime.Today;

    public record CreatePlanRequest(string Imo, Regime Regime, string? Title, bool CloneFromMrv = false);

    /// <summary>THETIS: değerlendirilen plan 1 yıl sonra "Outdated" olur (yıllık gözden geçirme).</summary>
    private static readonly TimeSpan OutdateAfter = TimeSpan.FromDays(365);
    /// <summary>GenerateVersion: THETIS onay penceresindeki "Generate MP document version" kutusu.</summary>
    public record NoteRequest(string? Note, bool GenerateVersion = false);

    // İlişki kuralları (sorumluluk, atama, akreditasyon) raporlarla ortak: ReportAccess
    private Task<bool> HasActiveResponsibility(Guid shipId, Guid companyId, Regime regime) => access.HasActiveResponsibility(shipId, companyId, regime);
    private Task<bool> AssignedVerifierAccredited(Guid shipId, Regime regime, Guid accountId) => access.AssignedVerifierAccredited(shipId, regime, accountId);
    private Task<bool> HasActiveAssignment(Guid shipId, Regime regime, Guid? verifierId) => access.HasActiveAssignment(shipId, regime, verifierId);

    public static MonitoringPlanEvent Event(MonitoringPlan plan, MonitoringPlanStatus from, MonitoringPlanStatus to,
        string trigger, Organization actor, ApplicationUser user, bool rejected, string? note) => new()
    {
        MonitoringPlanId = plan.Id, FromStatus = from, ToStatus = to, Trigger = trigger,
        ActorOrgType = actor.Type, ActorOrgName = actor.Name, ActorUserId = user.Id,
        Rejected = rejected, Note = note,
    };

    // ===================== Oluşturma (yeni sürüm) =====================
    /// <summary>Yeni İP taslağı (ŞİRKET). Aynı gemi+rejimde önceki aktif plan "Güncelliğini yitirdi"ye geçer.</summary>
    public async Task<Result<CreatedPlan>> Create(Actor actor, CreatePlanRequest req)
    {
        var user = actor.User; var org = actor.Organization;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Error.Forbidden();

        var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .FirstOrDefaultAsync(rp => rp.Ship.Imo == req.Imo && rp.CompanyId == org.Id && rp.Scope == LegalScopes.Of(req.Regime)
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (period is null) return Error.NotFound("You have no active responsibility for this ship.");
        // B4: zorunlu gemi bilgileri (ad, tip, bayrak) eksikse plan açılmaz (THETIS: önce Ship sekmesi tamamlanır)
        var missing = new[] { (period.Ship.Name, "Name"), (period.Ship.ShipType, "Ship type"), (period.Ship.Flag, "Flag") }
            .Where(x => string.IsNullOrWhiteSpace(x.Item1)).Select(x => x.Item2).ToList();
        if (missing.Count > 0)
            return Error.Invalid($"Please complete the mandatory ship particulars before creating a monitoring plan: {string.Join(", ", missing)}.");

        var prior = await db.MonitoringPlans
            .Where(p => p.ShipId == period.ShipId && p.Regime == req.Regime
                && p.Status != MonitoringPlanStatus.GuncelligiYitirdi && p.Status != MonitoringPlanStatus.Silindi)
            .OrderByDescending(p => p.Version).FirstOrDefaultAsync();
        var version = (prior?.Version ?? 0) + 1;

        if (prior is not null)
        {
            var from = prior.Status;
            prior.Status = MonitoringPlanStatus.GuncelligiYitirdi;
            prior.UpdatedAt = DateTime.UtcNow;
            db.MonitoringPlanEvents.Add(Event(prior, from, MonitoringPlanStatus.GuncelligiYitirdi,
                "SurumDegisimi", org, user!, false, $"Version {version} created."));
        }

        var plan = new MonitoringPlan
        {
            ShipId = period.ShipId, CompanyId = org.Id, Regime = req.Regime,
            Version = version, Status = MonitoringPlanStatus.Taslak, Title = req.Title,
        };
        db.MonitoringPlans.Add(plan);
        db.MonitoringPlanEvents.Add(Event(plan, MonitoringPlanStatus.Taslak, MonitoringPlanStatus.Taslak,
            "Olusturuldu", org, user!, false, req.CloneFromMrv ? "Sections cloned from the MRV Monitoring Plan." : null));

        // FEU planı: "Clone sections from MRV Monitoring Plan" → ortak tablolar (ekipman, yakıt tüketicileri) kopyalanır
        if (req.CloneFromMrv && req.Regime != Regime.Mrv)
        {
            var mrvPlan = await db.MonitoringPlans.AsNoTracking()
                .Where(p => p.ShipId == period.ShipId && p.CompanyId == org.Id && p.Regime == Regime.Mrv
                    && p.Status != MonitoringPlanStatus.GuncelligiYitirdi && p.Status != MonitoringPlanStatus.Silindi)
                .OrderByDescending(p => p.Version).Select(p => new { p.Id, p.SectionsJson }).FirstOrDefaultAsync();
            if (mrvPlan is null) return Error.Invalid("No MRV monitoring plan to clone sections from.");
            var mrvPlanId = mrvPlan.Id;
            plan.SectionsJson = mrvPlan.SectionsJson;   // Ship / Company / prosedür bölümleri de klonlanır
            var now = DateTime.UtcNow;
            var eq = await db.MeasurementEquipment.AsNoTracking().Where(x => x.MonitoringPlanId == mrvPlanId)
                .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).ToListAsync();
            var src = await db.EmissionSources.AsNoTracking().Where(x => x.MonitoringPlanId == mrvPlanId)
                .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).ToListAsync();
            db.MeasurementEquipment.AddRange(eq.Select((x, i) => new MeasurementEquipment
            {
                MonitoringPlanId = plan.Id, Name = x.Name, AppliedTo = x.AppliedTo,
                TechnicalDescription = x.TechnicalDescription, CreatedAt = now.AddMilliseconds(i),
            }));
            db.EmissionSources.AddRange(src.Select((x, i) => x.CopyFor(plan.Id, null, now.AddMilliseconds(i))));
        }
        await db.SaveChangesAsync();
        return new CreatedPlan(plan.Id, await DetailAsync(plan.Id, user!, org));
    }
    public Task<Result<object>> ChangeEquipmentAsync(Actor actor, Guid id, Guid? itemId, MeasurementEquipmentInput? input, CancellationToken token) =>
        EditPlanTablesAsync(actor, id, async plan =>
        {
            var items = await db.MeasurementEquipment.Where(item => item.MonitoringPlanId == id)
                .OrderBy(item => item.CreatedAt).ThenBy(item => item.Id).ToListAsync(token);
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
                    entry.MonitoringPlanId = plan.Id;
                    db.MeasurementEquipment.Add(entry);
                    items.Add(entry);
                    added = 1;
                }
            }
            return Ok(new { items = items.Select(MeasurementEquipmentItem.From), added });
        }, token);

    public Task<Result<object>> ChangeSourcesAsync(Actor actor, Guid id, Guid? itemId, EmissionSourceInput? input, CancellationToken token) =>
        EditPlanTablesAsync(actor, id, async plan =>
        {
            var items = await db.EmissionSources.Where(item => item.MonitoringPlanId == id)
                .OrderBy(item => item.CreatedAt).ThenBy(item => item.Id).ToListAsync(token);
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
                // THETIS: Number otomatik (1, 2, 3 …); düzenlemede korunur
                if (entry.Number.Length == 0)
                    entry.Number = target?.Number is { Length: > 0 } kept ? kept
                        : (items.Select(x => int.TryParse(x.Number, out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1).ToString();
                var key = EmissionSourceItem.Key(entry);
                var duplicate = items.Any(item => item != target && EmissionSourceItem.Key(item) == key);
                if (target is not null)
                {
                    if (duplicate) return Error.Conflict("This emission source is already in the table.");
                    var number = entry.Number;
                    input.ApplyTo(target);
                    target.Number = number;
                }
                else if (!duplicate)
                {
                    entry.MonitoringPlanId = plan.Id;
                    db.EmissionSources.Add(entry);
                    items.Add(entry);
                    added = 1;
                }
            }
            return Ok(new { items = items.Select(EmissionSourceItem.From), added });
        }, token);

    private async Task<Result<object>> EditPlanTablesAsync(Actor actor, Guid id, Func<MonitoringPlan, Task<Result<object>>> edit, CancellationToken token)
    {
        var user = actor.User; var org = actor.Organization;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Error.Forbidden();

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var plan = await db.MonitoringPlans.FromSqlInterpolated($"""
            SELECT * FROM "MonitoringPlans" WHERE "Id" = {id} AND "CompanyId" = {org.Id} FOR UPDATE
            """).FirstOrDefaultAsync(token);
        if (plan is null) return Error.NotFound();
        if (!await HasActiveResponsibility(plan.ShipId, org.Id, plan.Regime)) return Error.Forbidden();
        if (!EquipmentIsEditable(plan.Status))
            return Error.Conflict("This monitoring plan no longer allows equipment or emission source changes.", ErrorCodes.RecordLocked);

        var result = await edit(plan);
        if (db.ChangeTracker.HasChanges())
        {
            plan.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(token);
        }
        await transaction.CommitAsync(token);
        return result;
    }

    private static bool EquipmentIsEditable(MonitoringPlanStatus status) =>
        status is MonitoringPlanStatus.Taslak or MonitoringPlanStatus.Revizyonda;

    public record DocumentVersionRequest(string? Observations);
    public record ParticularsRequest(DateOnly CreationDate);

    /// <summary>Yeni belge sürümü kaydı (numara plan içinde artar).</summary>
    private async Task<MonitoringPlanDocumentVersion> AddDocumentVersionAsync(MonitoringPlan plan, Organization org, ApplicationUser user, string? observations)
    {
        var last = await db.MonitoringPlanDocumentVersions.Where(v => v.MonitoringPlanId == plan.Id)
            .Select(v => (int?)v.Number).MaxAsync() ?? 0;
        var version = new MonitoringPlanDocumentVersion
        {
            MonitoringPlanId = plan.Id, Number = last + 1, Status = plan.Status,
            UserId = user.Id, UserName = user.UserName, EntityType = org.Type, EntityName = org.Name,
            Observations = string.IsNullOrWhiteSpace(observations) ? null : observations.Trim(),
            ContentJson = await ContentSnapshotAsync(plan),   // eski sürümden Clone için
        };
        db.MonitoringPlanDocumentVersions.Add(version);
        return version;
    }

    /// <summary>Belge sürümü işlemlerinde yetki: planın şirketi (aktif sorumluluk) ya da atanmış doğrulayıcı.</summary>
    private async Task<(ApplicationUser? user, Organization? org, MonitoringPlan? plan, Error? error)> DocumentActorAsync(Actor actor, Guid id)
    {
        var user = actor.User; var org = actor.Organization;
        if (user!.Role == OrgRole.SaltOkuyucu) return (null, null, null, Error.Forbidden());
        var plan = await db.MonitoringPlans.FirstOrDefaultAsync(p => p.Id == id && p.Status != MonitoringPlanStatus.Silindi);
        if (plan is null) return (null, null, null, Error.NotFound());
        bool allowed = org!.Type switch
        {
            OrganizationType.Sirket => plan.CompanyId == org.Id && await HasActiveResponsibility(plan.ShipId, org.Id, plan.Regime),
            OrganizationType.Dogrulayici => plan.Status != MonitoringPlanStatus.Taslak && await HasActiveAssignment(plan.ShipId, plan.Regime, org.Id),
            _ => false,
        };
        return allowed ? (user, org, plan, null) : (null, null, null, Error.Forbidden());
    }

    /// <summary>THETIS "Generate MP document version": durum değişmeden planın anlık görüntüsü.</summary>
    public async Task<Result<object>> GenerateDocumentVersion(Actor actor, Guid id, DocumentVersionRequest? body)
    {
        var (user, org, plan, error) = await DocumentActorAsync(actor, id);
        if (error is not null) return error;
        await AddDocumentVersionAsync(plan!, org!, user!, body?.Observations);
        await db.SaveChangesAsync();
        return Ok(await DetailAsync(id, user!, org!));
    }

    /// <summary>MP revision › Actions › Edit: yalnız gözlem metni değişir.</summary>
    public async Task<Result<object>> EditDocumentVersion(Actor actor, Guid id, Guid versionId, DocumentVersionRequest body)
    {
        var (user, org, _, error) = await DocumentActorAsync(actor, id);
        if (error is not null) return error;
        var version = await db.MonitoringPlanDocumentVersions.FirstOrDefaultAsync(v => v.Id == versionId && v.MonitoringPlanId == id && !v.Deleted);
        if (version is null) return Error.NotFound();
        if (version.EntityType != org!.Type) return Error.Forbidden("Only the entity that generated this version can edit it.");
        version.Observations = string.IsNullOrWhiteSpace(body.Observations) ? null : body.Observations.Trim();
        await db.SaveChangesAsync();
        return Ok(await DetailAsync(id, user!, org));
    }

    /// <summary>MP revision › Actions › Delete: sürüm listeden kalkar (kayıt korunur).</summary>
    public async Task<Result<object>> DeleteDocumentVersion(Actor actor, Guid id, Guid versionId)
    {
        var (user, org, _, error) = await DocumentActorAsync(actor, id);
        if (error is not null) return error;
        var version = await db.MonitoringPlanDocumentVersions.FirstOrDefaultAsync(v => v.Id == versionId && v.MonitoringPlanId == id && !v.Deleted);
        if (version is null) return Error.NotFound();
        if (version.EntityType != org!.Type) return Error.Forbidden("Only the entity that generated this version can delete it.");
        version.Deleted = true;
        await db.SaveChangesAsync();
        return Ok(await DetailAsync(id, user!, org));
    }


    // ===================== Clone (THETIS: bölümler → gemiler → onay) =====================
    /// <summary>Plan içeriğinin değişmez kopyası: bölümler + ölçüm ekipmanı + emisyon kaynakları.</summary>
    private sealed record PlanContent(System.Text.Json.Nodes.JsonObject? Sections, List<MeasurementEquipment> Equipment, List<EmissionSource> Sources);

    private async Task<string> ContentSnapshotAsync(MonitoringPlan plan)
    {
        var eq = await db.MeasurementEquipment.AsNoTracking().Where(x => x.MonitoringPlanId == plan.Id)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).ToListAsync();
        var src = await db.EmissionSources.AsNoTracking().Where(x => x.MonitoringPlanId == plan.Id)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).ToListAsync();
        var sections = string.IsNullOrEmpty(plan.SectionsJson) ? null : System.Text.Json.Nodes.JsonNode.Parse(plan.SectionsJson)!.AsObject();
        return System.Text.Json.JsonSerializer.Serialize(new PlanContent(sections, eq, src));
    }

    /// <summary>Pencerede seçilen bölüm → plan bölüm anahtarları (Ship / Owner gemiye özgüdür, klonlanmaz).</summary>
    private static readonly Dictionary<string, string[]> CloneSectionKeys = new()
    {
        ["company"] = ["company", "contact"],
        ["measuringEquipment"] = ["procedures"],
        ["emissionSources"] = ["srcProc", "consumerProc"],
        ["fuelTanks"] = ["tanks"],
        ["fuelTypes"] = ["fuelTypes", "efProcedure"],
        ["fuelConsumption"] = ["fcProcedure", "fcCross", "fcDiff", "fcGaps"],
        ["navExemptions"] = ["navExempt"],
        ["navVoyages"] = ["navVoyages"],
        ["navDistance"] = ["navDistance"],
        ["navTime"] = ["navTime"],
        ["navGaps"] = ["navGapDist", "navGapTime"],
        ["cargoMain"] = ["cargoAmount"],
        ["cargoGaps"] = ["cargoGap"],
        ["controlActivities"] = ["qaProc", "reviewProc", "correctProc", "outsourceProc", "docProc"],
        ["furtherInfo"] = ["furtherProc"],
    };

    public record CloneRequest(string[] Imos, string[] Sections, bool GenerateVersion = false, Guid? VersionId = null);

    /// <summary>
    /// THETIS "Clone": seçilen bölümler filodaki seçilen gemilerin planına yazılır (plan yoksa yeni taslak açılır).
    /// Assessed / Submitted to Verifier (ve kilitli) planlar ile MP açılamayan gemiler atlanır; seçilmeyen bölümler değişmez.
    /// </summary>
    public async Task<Result<object>> Clone(Actor actor, Guid id, CloneRequest req)
    {
        var user = actor.User; var org = actor.Organization;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Error.Forbidden();
        var source = await db.MonitoringPlans.Include(p => p.Ship).AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id && p.CompanyId == org.Id && p.Status != MonitoringPlanStatus.Silindi);
        if (source is null) return Error.NotFound();
        if (!await HasActiveResponsibility(source.ShipId, org.Id, source.Regime)) return Error.Forbidden();

        var sections = (req.Sections ?? []).Distinct().ToArray();
        var imos = (req.Imos ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct().ToArray();
        if (sections.Length == 0 || sections.Any(x => !CloneSectionKeys.ContainsKey(x)))
            return Error.Invalid("Select the sections to clone.");
        if (imos.Length == 0 || imos.Length > 500) return Error.Invalid("Select the ships to clone the monitoring plan to.");
        bool copyEquipment = sections.Contains("measuringEquipment"), copySources = sections.Contains("emissionSources");
        if ((copySources || sections.Contains("fuelTanks")) && !copyEquipment)
            return Error.Invalid("Measuring equipment must be cloned together with CO2 emission sources and fuel tanks.");

        // kaynak içerik: güncel plan ya da seçilen belge sürümünün anlık görüntüsü
        string contentJson, origin;
        if (req.VersionId is Guid versionId)
        {
            var version = await db.MonitoringPlanDocumentVersions.AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == versionId && v.MonitoringPlanId == id && !v.Deleted);
            if (version is null) return Error.NotFound("Document version not found.");
            if (string.IsNullOrEmpty(version.ContentJson))
                return Error.Invalid("This document version has no stored content to clone.");
            contentJson = version.ContentJson;
            origin = $"Cloned from MP version {source.Version}.{version.Number:00} from ship {source.Ship.Name}, IMO {source.Ship.Imo}";
        }
        else
        {
            contentJson = await ContentSnapshotAsync(source);
            origin = $"Cloned from MP not versioned from ship {source.Ship.Name}, IMO {source.Ship.Imo}";
        }
        var content = System.Text.Json.JsonSerializer.Deserialize<PlanContent>(contentJson)!;
        var keys = sections.SelectMany(x => CloneSectionKeys[x]).ToArray();

        var cloned = new List<object>();
        var discarded = new List<object>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        foreach (var imo in imos)
        {
            var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
                .FirstOrDefaultAsync(rp => rp.Ship.Imo == imo && rp.CompanyId == org.Id && rp.Scope == LegalScopes.Of(source.Regime)
                    && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
            if (period is null) { discarded.Add(new { imo, name = (string?)null, reason = "Ship is not in your fleet." }); continue; }
            var ship = period.Ship;
            if (ship.Id == source.ShipId) { discarded.Add(new { imo, name = ship.Name, reason = "Source ship." }); continue; }
            if (string.IsNullOrWhiteSpace(ship.Name) || string.IsNullOrWhiteSpace(ship.ShipType) || string.IsNullOrWhiteSpace(ship.Flag))
            { discarded.Add(new { imo, name = ship.Name, reason = "Ship is not eligible for creating a Monitoring Plan." }); continue; }

            var target = await db.MonitoringPlans
                .Where(p => p.ShipId == ship.Id && p.Regime == source.Regime
                    && p.Status != MonitoringPlanStatus.GuncelligiYitirdi && p.Status != MonitoringPlanStatus.Silindi)
                .OrderByDescending(p => p.Version).FirstOrDefaultAsync();
            if (target is not null && !EquipmentIsEditable(target.Status))
            { discarded.Add(new { imo, name = ship.Name, reason = $"MP status {target.Status} cannot be overwritten." }); continue; }

            if (target is null)
            {
                var lastVersion = await db.MonitoringPlans.Where(p => p.ShipId == ship.Id && p.Regime == source.Regime)
                    .Select(p => (int?)p.Version).MaxAsync() ?? 0;
                target = new MonitoringPlan
                {
                    ShipId = ship.Id, CompanyId = org.Id, Regime = source.Regime,
                    Version = lastVersion + 1, Status = MonitoringPlanStatus.Taslak, Title = source.Title,
                };
                db.MonitoringPlans.Add(target);
                db.MonitoringPlanEvents.Add(Event(target, MonitoringPlanStatus.Taslak, MonitoringPlanStatus.Taslak, "Olusturuldu", org, user, false, origin + "."));
            }
            else
                db.MonitoringPlanEvents.Add(Event(target, target.Status, target.Status, "Klonlandi", org, user, false, origin + "."));

            // seçilen bölümler kaynağınkiyle değişir (kaynakta yoksa varsayılana döner); seçilmeyenler aynı kalır
            var targetSections = string.IsNullOrEmpty(target.SectionsJson)
                ? new System.Text.Json.Nodes.JsonObject()
                : System.Text.Json.Nodes.JsonNode.Parse(target.SectionsJson)!.AsObject();
            foreach (var key in keys)
            {
                var value = content.Sections?[key];
                if (value is null) targetSections.Remove(key); else targetSections[key] = value.DeepClone();
            }
            target.SectionsJson = targetSections.Count == 0 ? null : targetSections.ToJsonString();
            target.UpdatedAt = DateTime.UtcNow;

            var now = DateTime.UtcNow;
            if (copyEquipment)
            {
                db.MeasurementEquipment.RemoveRange(await db.MeasurementEquipment.Where(x => x.MonitoringPlanId == target.Id).ToListAsync());
                db.MeasurementEquipment.AddRange(content.Equipment.Select((x, i) => new MeasurementEquipment
                {
                    MonitoringPlanId = target.Id, Name = x.Name, AppliedTo = x.AppliedTo,
                    TechnicalDescription = x.TechnicalDescription, CreatedAt = now.AddMilliseconds(i),
                }));
            }
            if (copySources)
            {
                db.EmissionSources.RemoveRange(await db.EmissionSources.Where(x => x.MonitoringPlanId == target.Id).ToListAsync());
                db.EmissionSources.AddRange(content.Sources.Select((x, i) => x.CopyFor(target.Id, null, now.AddMilliseconds(i))));
            }
            await db.SaveChangesAsync();
            if (req.GenerateVersion)
            {
                await AddDocumentVersionAsync(target, org, user, origin);
                await db.SaveChangesAsync();
            }
            cloned.Add(new { imo, name = ship.Name, planId = target.Id });
        }
        await transaction.CommitAsync();
        return Ok(new { cloned, discarded });
    }

    private static readonly System.Text.RegularExpressions.Regex SectionKey = new("^[A-Za-z][A-Za-z0-9]{0,39}$");

    /// <summary>Plan bölümü kaydet (Ship, Owner, Company, prosedürler…): yalnız taslak / revizyonda, şirket.</summary>
    public async Task<Result<object>> SaveSection(Actor actor, Guid id, string key, System.Text.Json.JsonElement value)
    {
        var user = actor.User; var org = actor.Organization;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Error.Forbidden();
        // Önce "bu plan senin mi, düzenlenebilir mi?", sonra "girdi doğru mu?" (girdi hatası başkasının planının varlığını sızdırmaz)
        var plan = await db.MonitoringPlans.FirstOrDefaultAsync(p => p.Id == id && p.CompanyId == org.Id);
        if (plan is null) return Error.NotFound();
        if (!await HasActiveResponsibility(plan.ShipId, org.Id, plan.Regime)) return Error.Forbidden();
        if (!EquipmentIsEditable(plan.Status)) return Error.Conflict("Only a plan in Draft or Under Revision status can be edited.", ErrorCodes.RecordLocked);
        if (!SectionKey.IsMatch(key)) return Error.BadRequest("Invalid section.");
        if (value.ValueKind is not (System.Text.Json.JsonValueKind.Object or System.Text.Json.JsonValueKind.Array))
            return Error.BadRequest("Invalid section content.");
        var raw = value.GetRawText();
        if (raw.Length > 50_000) return Error.BadRequest("Section content is too long.");
        var sections = string.IsNullOrEmpty(plan.SectionsJson)
            ? new System.Text.Json.Nodes.JsonObject()
            : System.Text.Json.Nodes.JsonNode.Parse(plan.SectionsJson)!.AsObject();
        sections[key] = System.Text.Json.Nodes.JsonNode.Parse(raw);
        plan.SectionsJson = sections.ToJsonString();
        plan.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(await DetailAsync(id, user, org));
    }

    /// <summary>MP particulars › Edit: oluşturma tarihi (yalnız taslak / revizyonda, şirket).</summary>
    public async Task<Result<object>> EditParticulars(Actor actor, Guid id, ParticularsRequest body)
    {
        var user = actor.User; var org = actor.Organization;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Error.Forbidden();
        var plan = await db.MonitoringPlans.FirstOrDefaultAsync(p => p.Id == id && p.CompanyId == org.Id);
        if (plan is null) return Error.NotFound();
        if (!await HasActiveResponsibility(plan.ShipId, org.Id, plan.Regime)) return Error.Forbidden();
        if (!EquipmentIsEditable(plan.Status)) return Error.Conflict("Only a plan in Draft or Under Revision status can be edited.", ErrorCodes.RecordLocked);
        if (body.CreationDate > TurkeyTime.Today) return Error.Invalid("Creation date cannot be in the future.");
        plan.CreationDate = body.CreationDate;
        plan.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(await DetailAsync(id, user, org));
    }

    /// <summary>Değerlendirmesinden 1 yıl geçen planları "Eskidi"ye geçirir (sistem eylemi, olay günlüğüne yazılır).</summary>
    /// <summary>Zamanlanmış iş (ScheduledJobs) çalıştırır; okuma isteği veritabanına yazmaz.</summary>
    public async Task OutdateExpiredAsync()
    {
        var cutoff = DateTime.UtcNow - OutdateAfter;
        var candidates = await db.MonitoringPlans.Include(p => p.Events)
            .Where(p => p.Status == MonitoringPlanStatus.Degerlendirildi).ToListAsync();
        var changed = false;
        foreach (var plan in candidates)
        {
            var assessedAt = plan.Events.Where(e => !e.Rejected && e.ToStatus == MonitoringPlanStatus.Degerlendirildi)
                .Select(e => (DateTime?)e.At).Max();
            if (assessedAt is null || assessedAt > cutoff) continue;
            plan.Status = MonitoringPlanStatus.Eskidi;
            plan.UpdatedAt = DateTime.UtcNow;
            db.MonitoringPlanEvents.Add(new MonitoringPlanEvent
            {
                MonitoringPlanId = plan.Id, FromStatus = MonitoringPlanStatus.Degerlendirildi, ToStatus = MonitoringPlanStatus.Eskidi,
                Trigger = nameof(MpTrigger.Eskit), ActorOrgType = OrganizationType.SistemYonetimi, ActorOrgName = "System",
                Note = "One year after assessment — yearly review required.",
            });
            changed = true;
        }
        if (changed) await db.SaveChangesAsync();
    }

    public async Task<Result<object>> TransitionAsync(Actor actor, Guid id, MpTrigger trigger, string? note, bool generateVersion)
    {
        var user = actor.User; var org = actor.Organization;
        if (user!.Role == OrgRole.SaltOkuyucu) return Error.Forbidden();

        var plan = await db.MonitoringPlans.Include(p => p.Ship).FirstOrDefaultAsync(p => p.Id == id);
        if (plan is null) return Error.NotFound();
        // H71: aktörün göremediği plan yok sayılır — reddedilen deneme o planın geçmişine yazılmaz, varlığı da sızmaz
        if (!await Visible(db.MonitoringPlans, actor).AnyAsync(p => p.Id == id)) return Error.NotFound();

        // 1) Aktör yetkisi: doğru kurum türü + geçerli ilişki (gönderim ≠ doğrulama)
        var requiredType = MonitoringPlanWorkflow.ActorFor(trigger);
        bool authorized = org!.Type == requiredType && requiredType switch
        {
            OrganizationType.Sirket => plan.CompanyId == org.Id && await HasActiveResponsibility(plan.ShipId, org.Id, plan.Regime),
            OrganizationType.Dogrulayici => await HasActiveAssignment(plan.ShipId, plan.Regime, org.Id),
            _ => false,
        };
        if (!authorized)
            return await Reject(plan, trigger, org, user, ErrorKind.Forbidden,
                "You are not authorised to perform this action.", note ?? "Unauthorised actor.");
        // kurum içi rol: bağlayıcı adımı hazırlayıcı atamaz (onaylayıcı / kurum yöneticisi)
        if (MonitoringPlanWorkflow.RequiresApprover(trigger) && !actor.CanApprove)
            return await Reject(plan, trigger, org, user, ErrorKind.Forbidden, Actor.ApproverRequiredMessage,
                note ?? "Preparer: approver required.", ErrorCodes.ApproverRequired);

        // H32: boş plan doğrulayıcıya gönderilmez — en az bir emisyon kaynağı (MRV) gerekir
        if (trigger == MpTrigger.DogrulayiciyaGonder && plan.Regime == Regime.Mrv
            && !await db.EmissionSources.AnyAsync(x => x.MonitoringPlanId == plan.Id))
            return await Reject(plan, trigger, org, user, ErrorKind.Conflict,
                "The monitoring plan cannot be submitted while it is empty: add at least one emission source.", note ?? "Empty plan.");

        // 2) Ön koşul: doğrulayıcıya göndermek için o rejimde AKTİF atama şart (yoksa plan doğrulayıcıya ulaşamaz)
        if (trigger == MpTrigger.Degerlendir && !await AssignedVerifierAccredited(plan.ShipId, plan.Regime, org.Id))
            return await Reject(plan, trigger, org, user, ErrorKind.Forbidden,
                "The monitoring plan can only be assessed when the accreditation status is Accredited.", note ?? "Accreditation is not Accredited.");
        if (trigger == MpTrigger.DogrulayiciyaGonder && !await HasActiveAssignment(plan.ShipId, plan.Regime, null))
            return await Reject(plan, trigger, org, user, ErrorKind.Conflict,
                "Assign an accredited verifier for this regime first.", note ?? "No verifier assigned.");

        // 3) Durum geçişi tabloda tanımlı mı? (izinsiz geçiş → reddet + kaydet)
        if (!MonitoringPlanWorkflow.TryNext(plan.Status, trigger, out var to))
            return await Reject(plan, trigger, org, user, ErrorKind.Conflict,
                $"This action is not available for a monitoring plan in its current status.", note ?? "Invalid status change.");

        var fromStatus = plan.Status;
        plan.Status = to;
        plan.UpdatedAt = DateTime.UtcNow;
        db.MonitoringPlanEvents.Add(Event(plan, fromStatus, to, trigger.ToString(), org, user, false, note));
        // belge sürümü yalnız onay penceresinde "Generate MP document version" işaretlendiyse (THETIS)
        if (generateVersion && to != MonitoringPlanStatus.Silindi) await AddDocumentVersionAsync(plan, org, user, note);
        await db.SaveChangesAsync();
        await notifier.PlanTransitionedAsync(plan, trigger, note);
        return Ok(await DetailAsync(plan.Id, user, org));
    }

    /// <summary>İzinsiz/geçersiz geçiş: durum DEĞİŞMEZ; yalnız Rejected=true olayı eklenir (denetim izi).</summary>
    private async Task<Result<object>> Reject(MonitoringPlan plan, MpTrigger trigger, Organization org,
        ApplicationUser user, ErrorKind kind, string message, string note, string? code = null)
    {
        db.MonitoringPlanEvents.Add(Event(plan, plan.Status, plan.Status, trigger.ToString(), org, user, true, note));
        await db.SaveChangesAsync();
        return new Error(kind, message, Recorded: true, Code: code);
    }

    // ===================== Görüntüleme (rol-süzülü) =====================
    public async Task<Result<PlanList>> List(Actor actor)
    {
        var q = Visible(db.MonitoringPlans.Include(p => p.Ship), actor);
        var plans = await q.OrderByDescending(p => p.UpdatedAt).Select(p => new PlanListItem(
            p.Id, p.Ship.Imo, p.Ship.Name, p.Regime, p.Version, p.Status, p.Title, p.UpdatedAt)).ToListAsync();
        return new PlanList(plans.Count, plans);
    }
    public async Task<Result<PlanDetail>> Get(Actor actor, Guid id)
    {
        var user = actor.User; var org = actor.Organization;

        bool visible = await Visible(db.MonitoringPlans, actor).AnyAsync(p => p.Id == id);
        if (!visible) return Error.NotFound(); // görünmüyorsa varlığını sızdırma
        return await DetailAsync(id, user!, org!);
    }

    /// <summary>Rol + ilişki + belge durumuna göre görünür plan kümesi (rapor Tablo 41–42).</summary>
    public IQueryable<MonitoringPlan> Visible(IQueryable<MonitoringPlan> q, Actor actor)
    {
        var org = actor.Organization;
        var flagScope = actor.FlagScope;
        q = q.Where(p => p.Status != MonitoringPlanStatus.Silindi);   // silinen plan listelerde görünmez
        switch (org.Type)
        {
            case OrganizationType.Sirket:
                return q.Where(p => p.CompanyId == org.Id);
            case OrganizationType.Dogrulayici:
                // yalnız atandığı gemi+rejim; THETIS: taslağı da görüntüler ama Assessed / Submit to Company pasiftir
                // B18: akreditasyonu askıya alınmış / geri çekilmiş doğrulayıcı kurum atandığı gemileri artık görmez
                // (THETIS: Pending akreditasyonla görüntüleme sürer; değerlendirme yalnız Accredited)
                var assigned = db.VerifierAssignments.Where(a => (a.VerifierId == org.Id || a.Verifier.ParentOrganizationId == org.Id)
                    && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today)
                    && !db.VerifierAccreditations.Any(ac => ac.VerifierId == a.VerifierId && ac.IsActive
                        && (ac.Status == AccreditationStatus.Suspended || ac.Status == AccreditationStatus.Withdrawn)));
                return q.Where(p => assigned.Any(a => a.ShipId == p.ShipId && a.Regime == p.Regime));
            case OrganizationType.YetkiliIdare:
                // yalnız kendisine SUNULMUŞ planlar (görüntüleme ≠ karar); sonradan yeni sürümle geride kalsa da sunulmuş plan
                // görünmeye devam eder (plan içeriği gönderimde kilitlidir). Bayrak devleti yalnız kendi bayrağındaki gemiler
                q = q.Where(p => p.Status == MonitoringPlanStatus.IdareyeSunuldu
                    || p.Events.Any(e => !e.Rejected && e.Trigger == nameof(MpTrigger.IdareyeSun)));
                if (flagScope is not null)
                {
                    var flags = flagScope;
                    q = q.Where(p => p.Ship.Flag != null && flags.Contains(p.Ship.Flag));
                }
                return q;
            default:
                return q.Where(_ => false); // Sistem yönetimi iş verisi içeriğini görmez
        }
    }

    public async Task<PlanDetail> DetailAsync(Guid id, ApplicationUser user, Organization actor)
    {
        var plan = await db.MonitoringPlans.Include(p => p.Ship).Include(p => p.Events)
            .FirstAsync(p => p.Id == id);
        var equipment = await db.MeasurementEquipment.AsNoTracking()
            .Where(item => item.MonitoringPlanId == id).OrderBy(item => item.CreatedAt).ThenBy(item => item.Id)
            .Select(item => new MeasurementEquipmentItem(item.Id, item.Name, item.AppliedTo, item.TechnicalDescription))
            .ToListAsync();
        var sources = (await db.EmissionSources.AsNoTracking()
            .Where(item => item.MonitoringPlanId == id).OrderBy(item => item.CreatedAt).ThenBy(item => item.Id)
            .ToListAsync()).Select(EmissionSourceItem.From);
        var userIds = plan.Events.Select(e => e.ActorUserId).Where(x => x != null).Distinct().ToList();
        var userNames = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.UserName ?? "");
        var companyName = await db.Organizations.AsNoTracking().Where(o => o.Id == plan.CompanyId).Select(o => o.Name).FirstOrDefaultAsync();
        var verifierName = await db.VerifierAssignments.AsNoTracking()
            .Where(a => a.ShipId == plan.ShipId && a.Regime == plan.Regime && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today))
            .Join(db.Organizations, a => a.VerifierId, o => o.Id, (a, o) => o.Name).FirstOrDefaultAsync();
        var canEditEquipment = EquipmentIsEditable(plan.Status) && actor.Type == OrganizationType.Sirket &&
            plan.CompanyId == actor.Id && user.Role != OrgRole.SaltOkuyucu &&
            await HasActiveResponsibility(plan.ShipId, actor.Id, plan.Regime);
        var documentVersions = (await db.MonitoringPlanDocumentVersions.AsNoTracking()
            .Where(v => v.MonitoringPlanId == id && !v.Deleted).OrderBy(v => v.Number).ToListAsync())
            .Select(v => new PlanDocumentVersion(v.Id, v.Number, $"{plan.Version}.{v.Number:00}", v.At, v.Status,
                v.UserName, v.EntityType, v.EntityName, v.Observations, v.EntityType == actor.Type, v.ContentJson != null)).ToList();
        return new PlanDetail(
            plan.Id, plan.Ship.Imo, plan.Ship.Name, plan.Regime, plan.Version, plan.Status, plan.Title, plan.CreatedAt, plan.UpdatedAt,
            plan.CreationDate ?? TurkeyTime.DateOf(plan.CreatedAt),
            string.IsNullOrEmpty(plan.SectionsJson) ? null : System.Text.Json.JsonDocument.Parse(plan.SectionsJson).RootElement,
            documentVersions, equipment, [.. sources], canEditEquipment, companyName, verifierName,
            // hazırlayıcıya bağlayıcı adımlar sunulmaz (sunucu ayrıca reddeder)
            [.. MonitoringPlanWorkflow.TriggersFrom(plan.Status)
                .Where(t => !MonitoringPlanWorkflow.RequiresApprover(t) || user.Role is OrgRole.KurumYoneticisi or OrgRole.Onaylayici)
                .Select(t => t.ToString())],
            MonitoringPlanWorkflow.IsTerminal(plan.Status),
            [.. plan.Events.OrderBy(e => e.At).Select(e => new PlanEventView(e.FromStatus, e.ToStatus, e.Trigger, e.ActorOrgType,
                e.ActorOrgName, e.Rejected, e.Note, e.At,
                e.ActorUserId != null && userNames.TryGetValue(e.ActorUserId, out var n) ? n : null))]);
    }
}

/// <summary>Oluşturulan planın kimliği ve detayı (Api "201 Created" yanıtı için).</summary>
public sealed record CreatedPlan(Guid Id, PlanDetail Detail);

/// <summary>Plan durum değiştirdiğinde ilgili kişilere haber verir (e-posta + mesaj panosu); Api uygular.</summary>
public interface IPlanNotifier
{
    Task PlanTransitionedAsync(MonitoringPlan plan, MpTrigger trigger, string? note);
}
