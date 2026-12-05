using MrvTr.Application.Sources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Domain.Monitoring;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Controllers;

/// <summary>
/// İzleme Planı (İP) yaşam döngüsü — rapor Tablo 26, YG-021…027. Durum yalnız
/// <see cref="MonitoringPlanWorkflow"/> üzerinden ilerler; controller durumu elle değiştirmez.
/// Üç değişmez ilke uygulanır:
///  • gönderim ≠ doğrulama ≠ idari görünüm: her tetikleyiciyi yalnız ilgili kurum türü yapar;
///  • erişim = kurum + ilişki (şirket→sorumluluk, doğrulayıcı→atama) + belge durumu;
///  • izinsiz/geçersiz geçiş REDDEDİLİR ama durum-olayı günlüğüne Rejected=true olarak KAYDEDİLİR.
/// </summary>
[Authorize]
[ApiController]
[Route("api/monitoring-plans")]
public partial class MonitoringPlansController(MrvTrDbContext db, UserManager<ApplicationUser> userManager,
    MrvTr.Api.Services.EmailSender mail, MrvTr.Api.Services.MessageBoard board) : ControllerBase
{
    private static DateOnly Today => TurkeyTime.Today;

    public record CreatePlanRequest(string Imo, Regime Regime, string? Title, bool CloneFromMrv = false);

    /// <summary>THETIS: değerlendirilen plan 1 yıl sonra "Outdated" olur (yıllık gözden geçirme).</summary>
    private static readonly TimeSpan OutdateAfter = TimeSpan.FromDays(365);
    /// <summary>GenerateVersion: THETIS onay penceresindeki "Generate MP document version" kutusu.</summary>
    public record NoteRequest(string? Note, bool GenerateVersion = false);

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

    private static MonitoringPlanEvent Event(MonitoringPlan plan, MonitoringPlanStatus from, MonitoringPlanStatus to,
        string trigger, Organization actor, ApplicationUser user, bool rejected, string? note) => new()
    {
        MonitoringPlanId = plan.Id, FromStatus = from, ToStatus = to, Trigger = trigger,
        ActorOrgType = actor.Type, ActorOrgName = actor.Name, ActorUserId = user.Id,
        Rejected = rejected, Note = note,
    };

    // ===================== Oluşturma (yeni sürüm) =====================
    /// <summary>Yeni İP taslağı (ŞİRKET). Aynı gemi+rejimde önceki aktif plan "Güncelliğini yitirdi"ye geçer.</summary>
    [HttpPost]
    public async Task<IActionResult> Create(CreatePlanRequest req)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Forbid();

        var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .FirstOrDefaultAsync(rp => rp.Ship.Imo == req.Imo && rp.CompanyId == org.Id && rp.Scope == LegalScopes.Of(req.Regime)
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (period is null) return NotFound(new { message = "You have no active responsibility for this ship." });
        // B4: zorunlu gemi bilgileri (ad, tip, bayrak) eksikse plan açılmaz (THETIS: önce Ship sekmesi tamamlanır)
        var missing = new[] { (period.Ship.Name, "Name"), (period.Ship.ShipType, "Ship type"), (period.Ship.Flag, "Flag") }
            .Where(x => string.IsNullOrWhiteSpace(x.Item1)).Select(x => x.Item2).ToList();
        if (missing.Count > 0)
            return UnprocessableEntity(new { message = $"Please complete the mandatory ship particulars before creating a monitoring plan: {string.Join(", ", missing)}." });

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
            if (mrvPlan is null) return UnprocessableEntity(new { message = "No MRV monitoring plan to clone sections from." });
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
        return Created($"/api/monitoring-plans/{plan.Id}", await DetailAsync(plan.Id, user!, org));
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

    // Ekle / düzenle / sil (input null = sil). Aynı satır iki kez eklenmez.
    private Task<IActionResult> ChangeEquipmentAsync(Guid id, Guid? itemId, MeasurementEquipmentInput? input, CancellationToken token) =>
        EditPlanTablesAsync(id, async plan =>
        {
            var items = await db.MeasurementEquipment.Where(item => item.MonitoringPlanId == id)
                .OrderBy(item => item.CreatedAt).ThenBy(item => item.Id).ToListAsync(token);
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
                    entry.MonitoringPlanId = plan.Id;
                    db.MeasurementEquipment.Add(entry);
                    items.Add(entry);
                    added = 1;
                }
            }
            return Ok(new { items = items.Select(MeasurementEquipmentItem.From), added });
        }, token);

    private Task<IActionResult> ChangeSourcesAsync(Guid id, Guid? itemId, EmissionSourceInput? input, CancellationToken token) =>
        EditPlanTablesAsync(id, async plan =>
        {
            var items = await db.EmissionSources.Where(item => item.MonitoringPlanId == id)
                .OrderBy(item => item.CreatedAt).ThenBy(item => item.Id).ToListAsync(token);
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
                // THETIS: Number otomatik (1, 2, 3 …); düzenlemede korunur
                if (entry.Number.Length == 0)
                    entry.Number = target?.Number is { Length: > 0 } kept ? kept
                        : (items.Select(x => int.TryParse(x.Number, out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1).ToString();
                var key = EmissionSourceItem.Key(entry);
                var duplicate = items.Any(item => item != target && EmissionSourceItem.Key(item) == key);
                if (target is not null)
                {
                    if (duplicate) return Conflict(new { message = "This emission source is already in the table." });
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

    private async Task<IActionResult> EditPlanTablesAsync(Guid id, Func<MonitoringPlan, Task<IActionResult>> edit, CancellationToken token)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Forbid();

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var plan = await db.MonitoringPlans.FromSqlInterpolated($"""
            SELECT * FROM "MonitoringPlans" WHERE "Id" = {id} AND "CompanyId" = {org.Id} FOR UPDATE
            """).FirstOrDefaultAsync(token);
        if (plan is null) return NotFound();
        if (!await HasActiveResponsibility(plan.ShipId, org.Id, plan.Regime)) return Forbid();
        if (!EquipmentIsEditable(plan.Status))
            return Conflict(new { message = "This monitoring plan no longer allows equipment or emission source changes." });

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

    // ===================== Durum geçişleri =====================
    [HttpPost("{id:guid}/submit")]
    public Task<IActionResult> Submit(Guid id, NoteRequest? body) => TransitionAsync(id, MpTrigger.DogrulayiciyaGonder, body?.Note, body?.GenerateVersion == true);

    [HttpPost("{id:guid}/assess")]
    public Task<IActionResult> Assess(Guid id, NoteRequest? body) => TransitionAsync(id, MpTrigger.Degerlendir, body?.Note, body?.GenerateVersion == true);

    [HttpPost("{id:guid}/request-revision")]
    public Task<IActionResult> RequestRevision(Guid id, NoteRequest? body) => TransitionAsync(id, MpTrigger.RevizyonIste, body?.Note, body?.GenerateVersion == true);

    [HttpPost("{id:guid}/revise")]
    public Task<IActionResult> Revise(Guid id, NoteRequest? body) => TransitionAsync(id, MpTrigger.RevizyonaAl, body?.Note, body?.GenerateVersion == true);

    [HttpPost("{id:guid}/submit-to-authority")]
    public Task<IActionResult> SubmitToAuthority(Guid id, NoteRequest? body) => TransitionAsync(id, MpTrigger.IdareyeSun, body?.Note, body?.GenerateVersion == true);

    /// <summary>THETIS "Revalidate": eskimiş (Outdated) plan değişiklik gerekmeden yeniden Assessed olur.</summary>
    [HttpPost("{id:guid}/revalidate")]
    public Task<IActionResult> Revalidate(Guid id, NoteRequest? body) => TransitionAsync(id, MpTrigger.YenidenDogrula, body?.Note, body?.GenerateVersion == true);

    /// <summary>THETIS "Delete": taslak / revizyondaki plan silinir (Deleted; olay günlüğü korunur).</summary>
    [HttpPost("{id:guid}/delete")]
    public Task<IActionResult> Delete(Guid id, NoteRequest? body) => TransitionAsync(id, MpTrigger.Sil, body?.Note, body?.GenerateVersion == true);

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
    private async Task<(ApplicationUser? user, Organization? org, MonitoringPlan? plan, IActionResult? error)> DocumentActorAsync(Guid id)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return (null, null, null, error);
        if (user!.Role == OrgRole.SaltOkuyucu) return (null, null, null, Forbid());
        var plan = await db.MonitoringPlans.FirstOrDefaultAsync(p => p.Id == id && p.Status != MonitoringPlanStatus.Silindi);
        if (plan is null) return (null, null, null, NotFound());
        bool allowed = org!.Type switch
        {
            OrganizationType.Sirket => plan.CompanyId == org.Id && await HasActiveResponsibility(plan.ShipId, org.Id, plan.Regime),
            OrganizationType.Dogrulayici => plan.Status != MonitoringPlanStatus.Taslak && await HasActiveAssignment(plan.ShipId, plan.Regime, org.Id),
            _ => false,
        };
        return allowed ? (user, org, plan, null) : (null, null, null, Forbid());
    }

    /// <summary>THETIS "Generate MP document version": durum değişmeden planın anlık görüntüsü.</summary>
    [HttpPost("{id:guid}/document-versions")]
    public async Task<IActionResult> GenerateDocumentVersion(Guid id, DocumentVersionRequest? body)
    {
        var (user, org, plan, error) = await DocumentActorAsync(id);
        if (error is not null) return error;
        await AddDocumentVersionAsync(plan!, org!, user!, body?.Observations);
        await db.SaveChangesAsync();
        return Ok(await DetailAsync(id, user!, org!));
    }

    /// <summary>MP revision › Actions › Edit: yalnız gözlem metni değişir.</summary>
    [HttpPut("{id:guid}/document-versions/{versionId:guid}")]
    public async Task<IActionResult> EditDocumentVersion(Guid id, Guid versionId, DocumentVersionRequest body)
    {
        var (user, org, _, error) = await DocumentActorAsync(id);
        if (error is not null) return error;
        var version = await db.MonitoringPlanDocumentVersions.FirstOrDefaultAsync(v => v.Id == versionId && v.MonitoringPlanId == id && !v.Deleted);
        if (version is null) return NotFound();
        if (version.EntityType != org!.Type) return StatusCode(StatusCodes.Status403Forbidden, new { message = "Only the entity that generated this version can edit it." });
        version.Observations = string.IsNullOrWhiteSpace(body.Observations) ? null : body.Observations.Trim();
        await db.SaveChangesAsync();
        return Ok(await DetailAsync(id, user!, org));
    }

    /// <summary>MP revision › Actions › Delete: sürüm listeden kalkar (kayıt korunur).</summary>
    [HttpDelete("{id:guid}/document-versions/{versionId:guid}")]
    public async Task<IActionResult> DeleteDocumentVersion(Guid id, Guid versionId)
    {
        var (user, org, _, error) = await DocumentActorAsync(id);
        if (error is not null) return error;
        var version = await db.MonitoringPlanDocumentVersions.FirstOrDefaultAsync(v => v.Id == versionId && v.MonitoringPlanId == id && !v.Deleted);
        if (version is null) return NotFound();
        if (version.EntityType != org!.Type) return StatusCode(StatusCodes.Status403Forbidden, new { message = "Only the entity that generated this version can delete it." });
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
    [HttpPost("{id:guid}/clone")]
    public async Task<IActionResult> Clone(Guid id, CloneRequest req)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Forbid();
        var source = await db.MonitoringPlans.Include(p => p.Ship).AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id && p.CompanyId == org.Id && p.Status != MonitoringPlanStatus.Silindi);
        if (source is null) return NotFound();
        if (!await HasActiveResponsibility(source.ShipId, org.Id, source.Regime)) return Forbid();

        var sections = (req.Sections ?? []).Distinct().ToArray();
        var imos = (req.Imos ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct().ToArray();
        if (sections.Length == 0 || sections.Any(x => !CloneSectionKeys.ContainsKey(x)))
            return UnprocessableEntity(new { message = "Select the sections to clone." });
        if (imos.Length == 0 || imos.Length > 500) return UnprocessableEntity(new { message = "Select the ships to clone the monitoring plan to." });
        bool copyEquipment = sections.Contains("measuringEquipment"), copySources = sections.Contains("emissionSources");
        if ((copySources || sections.Contains("fuelTanks")) && !copyEquipment)
            return UnprocessableEntity(new { message = "Measuring equipment must be cloned together with CO2 emission sources and fuel tanks." });

        // kaynak içerik: güncel plan ya da seçilen belge sürümünün anlık görüntüsü
        string contentJson, origin;
        if (req.VersionId is Guid versionId)
        {
            var version = await db.MonitoringPlanDocumentVersions.AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == versionId && v.MonitoringPlanId == id && !v.Deleted);
            if (version is null) return NotFound(new { message = "Document version not found." });
            if (string.IsNullOrEmpty(version.ContentJson))
                return UnprocessableEntity(new { message = "This document version has no stored content to clone." });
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
    [HttpPut("{id:guid}/sections/{key}")]
    public async Task<IActionResult> SaveSection(Guid id, string key, System.Text.Json.JsonElement value)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Forbid();
        if (!SectionKey.IsMatch(key)) return BadRequest(new { message = "Invalid section." });
        if (value.ValueKind is not (System.Text.Json.JsonValueKind.Object or System.Text.Json.JsonValueKind.Array))
            return BadRequest(new { message = "Invalid section content." });
        var raw = value.GetRawText();
        if (raw.Length > 50_000) return BadRequest(new { message = "Section content is too long." });
        var plan = await db.MonitoringPlans.FirstOrDefaultAsync(p => p.Id == id && p.CompanyId == org.Id);
        if (plan is null) return NotFound();
        if (!await HasActiveResponsibility(plan.ShipId, org.Id, plan.Regime)) return Forbid();
        if (!EquipmentIsEditable(plan.Status)) return Conflict(new { message = "Only a plan in Draft or Under Revision status can be edited." });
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
    [HttpPut("{id:guid}/particulars")]
    public async Task<IActionResult> EditParticulars(Guid id, ParticularsRequest body)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (org!.Type != OrganizationType.Sirket || user!.Role == OrgRole.SaltOkuyucu) return Forbid();
        var plan = await db.MonitoringPlans.FirstOrDefaultAsync(p => p.Id == id && p.CompanyId == org.Id);
        if (plan is null) return NotFound();
        if (!await HasActiveResponsibility(plan.ShipId, org.Id, plan.Regime)) return Forbid();
        if (!EquipmentIsEditable(plan.Status)) return Conflict(new { message = "Only a plan in Draft or Under Revision status can be edited." });
        if (body.CreationDate > TurkeyTime.Today) return UnprocessableEntity(new { message = "Creation date cannot be in the future." });
        plan.CreationDate = body.CreationDate;
        plan.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(await DetailAsync(id, user, org));
    }

    /// <summary>Değerlendirmesinden 1 yıl geçen planları "Eskidi"ye geçirir (sistem eylemi, olay günlüğüne yazılır).</summary>
    private async Task OutdateExpiredAsync()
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

    /// <summary>H69 / H33: plan durum değişikliği karşı tarafa bildirilir (doğrulayıcı kararı + gerekçe şirkete; gönderim doğrulayıcıya).</summary>
    private async Task NotifyPlanAsync(MonitoringPlan plan, MpTrigger trigger, string? note)
    {
        MrvTr.Api.Services.EmailSender.L? title = trigger switch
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
        MrvTr.Api.Services.EmailSender.L subject = new($"[MRV-TR] Monitoring plan {ship.Name} (IMO {ship.Imo}): {title.En}",
            $"[MRV-TR] İzleme planı {ship.Name} (IMO {ship.Imo}): {title.Tr}");
        var name = System.Net.WebUtility.HtmlEncode(ship.Name);
        var body = new MrvTr.Api.Services.EmailSender.L($"<p>The monitoring plan of {name} (IMO {ship.Imo}) has been {title.En}.</p>",
                $"<p>{name} (IMO {ship.Imo}) gemisinin izleme planı {title.Tr}.</p>")
            + (string.IsNullOrWhiteSpace(note) ? "" : new MrvTr.Api.Services.EmailSender.L($"<p><b>Comments:</b> {System.Net.WebUtility.HtmlEncode(note)}</p>",
                $"<p><b>Açıklama:</b> {System.Net.WebUtility.HtmlEncode(note)}</p>"))
            + MrvTr.Api.Services.EmailSender.NoReply;
        foreach (var email in to.Distinct())
            await mail.SendAsync(email, subject, body);
        // H19: aynı kişilerin mesaj panosu
        await board.ToEmailsAsync(to, trigger == MpTrigger.RevizyonIste ? MessageLevel.Warning : MessageLevel.Info,
            $"Monitoring plan {ship.Name} (IMO {ship.Imo}): {title.En}." + (string.IsNullOrWhiteSpace(note) ? "" : $" {note}"),
            $"#private/myfleet/ship/{ship.Imo}/{(plan.Regime == Regime.FuelEu ? "feu-mp" : "mrv-mp")}/{plan.Id}/mp-particulars");
    }

    private async Task<IActionResult> TransitionAsync(Guid id, MpTrigger trigger, string? note, bool generateVersion)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        if (user!.Role == OrgRole.SaltOkuyucu) return Forbid();

        var plan = await db.MonitoringPlans.Include(p => p.Ship).FirstOrDefaultAsync(p => p.Id == id);
        if (plan is null) return NotFound();
        // H71: aktörün göremediği plan yok sayılır — reddedilen deneme o planın geçmişine yazılmaz, varlığı da sızmaz
        if (!await Visible(db.MonitoringPlans, org!).AnyAsync(p => p.Id == id)) return NotFound();

        // 1) Aktör yetkisi: doğru kurum türü + geçerli ilişki (gönderim ≠ doğrulama)
        var requiredType = MonitoringPlanWorkflow.ActorFor(trigger);
        bool authorized = org!.Type == requiredType && requiredType switch
        {
            OrganizationType.Sirket => plan.CompanyId == org.Id && await HasActiveResponsibility(plan.ShipId, org.Id, plan.Regime),
            OrganizationType.Dogrulayici => await HasActiveAssignment(plan.ShipId, plan.Regime, org.Id),
            _ => false,
        };
        if (!authorized)
            return await Reject(plan, trigger, org, user, StatusCodes.Status403Forbidden,
                "You are not authorised to perform this action.", note ?? "Unauthorised actor.");

        // H32: boş plan doğrulayıcıya gönderilmez — en az bir emisyon kaynağı (MRV) gerekir
        if (trigger == MpTrigger.DogrulayiciyaGonder && plan.Regime == Regime.Mrv
            && !await db.EmissionSources.AnyAsync(x => x.MonitoringPlanId == plan.Id))
            return await Reject(plan, trigger, org, user, StatusCodes.Status409Conflict,
                "The monitoring plan cannot be submitted while it is empty: add at least one emission source.", note ?? "Empty plan.");

        // 2) Ön koşul: doğrulayıcıya göndermek için o rejimde AKTİF atama şart (yoksa plan doğrulayıcıya ulaşamaz)
        if (trigger == MpTrigger.Degerlendir && !await AssignedVerifierAccredited(plan.ShipId, plan.Regime, org.Id))
            return await Reject(plan, trigger, org, user, StatusCodes.Status403Forbidden,
                "The monitoring plan can only be assessed when the accreditation status is Accredited.", note ?? "Accreditation is not Accredited.");
        if (trigger == MpTrigger.DogrulayiciyaGonder && !await HasActiveAssignment(plan.ShipId, plan.Regime, null))
            return await Reject(plan, trigger, org, user, StatusCodes.Status409Conflict,
                "Assign an accredited verifier for this regime first.", note ?? "No verifier assigned.");

        // 3) Durum geçişi tabloda tanımlı mı? (izinsiz geçiş → reddet + kaydet)
        if (!MonitoringPlanWorkflow.TryNext(plan.Status, trigger, out var to))
            return await Reject(plan, trigger, org, user, StatusCodes.Status409Conflict,
                $"This action is not available for a monitoring plan in its current status.", note ?? "Invalid status change.");

        var fromStatus = plan.Status;
        plan.Status = to;
        plan.UpdatedAt = DateTime.UtcNow;
        db.MonitoringPlanEvents.Add(Event(plan, fromStatus, to, trigger.ToString(), org, user, false, note));
        // belge sürümü yalnız onay penceresinde "Generate MP document version" işaretlendiyse (THETIS)
        if (generateVersion && to != MonitoringPlanStatus.Silindi) await AddDocumentVersionAsync(plan, org, user, note);
        await db.SaveChangesAsync();
        await NotifyPlanAsync(plan, trigger, note);
        return Ok(await DetailAsync(plan.Id, user, org));
    }

    /// <summary>İzinsiz/geçersiz geçiş: durum DEĞİŞMEZ; yalnız Rejected=true olayı eklenir (denetim izi).</summary>
    private async Task<IActionResult> Reject(MonitoringPlan plan, MpTrigger trigger, Organization org,
        ApplicationUser user, int status, string message, string note)
    {
        db.MonitoringPlanEvents.Add(Event(plan, plan.Status, plan.Status, trigger.ToString(), org, user, true, note));
        await db.SaveChangesAsync();
        return StatusCode(status, new { message, recorded = true });
    }

    // ===================== Görüntüleme (rol-süzülü) =====================
    [HttpGet]
    public async Task<IActionResult> List()
    {
        var (_, org, error) = await ActorAsync();
        if (error is not null) return error;
        await OutdateExpiredAsync();

        var q = Visible(db.MonitoringPlans.Include(p => p.Ship), org!);
        var plans = await q.OrderByDescending(p => p.UpdatedAt).Select(p => new
        {
            p.Id, imo = p.Ship.Imo, shipName = p.Ship.Name, regime = p.Regime.ToString(),
            p.Version, status = p.Status.ToString(), p.Title, p.UpdatedAt,
        }).ToListAsync();
        return Ok(new { count = plans.Count, plans });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        await OutdateExpiredAsync();

        bool visible = await Visible(db.MonitoringPlans, org!).AnyAsync(p => p.Id == id);
        if (!visible) return NotFound(); // görünmüyorsa varlığını sızdırma
        return Ok(await DetailAsync(id, user!, org!));
    }

    /// <summary>Rol + ilişki + belge durumuna göre görünür plan kümesi (rapor Tablo 41–42).</summary>
    private IQueryable<MonitoringPlan> Visible(IQueryable<MonitoringPlan> q, Organization org)
    {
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
                // yalnız kendisine SUNULMUŞ planlar (görüntüleme ≠ karar); bayrak devleti yalnız kendi bayrağındaki gemiler
                q = q.Where(p => p.Status == MonitoringPlanStatus.IdareyeSunuldu);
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

    private async Task<object> DetailAsync(Guid id, ApplicationUser user, Organization actor)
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
        return new
        {
            plan.Id, imo = plan.Ship.Imo, shipName = plan.Ship.Name, regime = plan.Regime.ToString(),
            plan.Version, status = plan.Status.ToString(), plan.Title, plan.CreatedAt, plan.UpdatedAt,
            creationDate = plan.CreationDate ?? TurkeyTime.DateOf(plan.CreatedAt),
            sections = string.IsNullOrEmpty(plan.SectionsJson) ? (System.Text.Json.JsonElement?)null : System.Text.Json.JsonDocument.Parse(plan.SectionsJson).RootElement,
            documentVersions = (await db.MonitoringPlanDocumentVersions.AsNoTracking()
                .Where(v => v.MonitoringPlanId == id && !v.Deleted).OrderBy(v => v.Number).ToListAsync())
                .Select(v => new
                {
                    v.Id, v.Number, version = $"{plan.Version}.{v.Number:00}", v.At, status = v.Status.ToString(),
                    v.UserName, entityType = v.EntityType.ToString(), v.EntityName, v.Observations,
                    canEdit = v.EntityType == actor.Type, hasContent = v.ContentJson != null,
                }),
            equipment, sources, canEditEquipment, companyName, verifierName,
            availableTriggers = MonitoringPlanWorkflow.TriggersFrom(plan.Status).Select(t => t.ToString()),
            terminal = MonitoringPlanWorkflow.IsTerminal(plan.Status),
            events = plan.Events.OrderBy(e => e.At).Select(e => new
            {
                from = e.FromStatus.ToString(), to = e.ToStatus.ToString(), e.Trigger,
                actorOrgType = e.ActorOrgType.ToString(), e.ActorOrgName, e.Rejected, e.Note, e.At,
                actorUserName = e.ActorUserId != null && userNames.TryGetValue(e.ActorUserId, out var n) ? n : null,
            }),
        };
    }
}
