using MrvTr.Application.Annual;
using MrvTr.Application.Sources;
using MrvTr.Api.Hosting;
using MrvTr.Application.Common;
using MrvTr.Application.Reports;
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
public partial class EmissionReportsController(MrvTrDbContext db, MrvTr.Api.Services.ActorResolver actors,
    ReportAccess access, ReportTransitionService transitions, ReportContent reportContent, ReportQueries queries,
    ReportCommands commands, ReportTables tables) : ControllerBase
{
    // Rapor geçişinin kuralları servis katmanında (MrvTr.Application.Reports.ReportTransitionService),
    // bildirimler MrvTr.Application.Reports.ReportNotifier'da. Aşağıdaki yönlendirmeler o tek kopyayı çağırır.
    private static bool InfoRequestOpen(IEnumerable<EmissionReportEvent> events) => ReportTransitionService.InfoRequestOpen(events);

    private static DateOnly Today => TurkeyTime.Today;

    public record TransitionRequest(ErTrigger Trigger, string? Note);
    public record VersionRequest(string? Observations);

    private async Task<(ApplicationUser? user, Organization? org, IActionResult? error)> ActorAsync()
    {
        var (resolved, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return (null, null, error);
        actor = resolved!;
        flagScope = actor.FlagScope;
        return (actor.User, actor.Organization, null);
    }

    /// <summary>İsteği yapan (ActorAsync sonrası dolu).</summary>
    private Actor actor = null!;
    /// <summary>Bayrak devleti hesabı: yalnız kendi bayraklarındaki gemiler; diğerleri için null.</summary>
    private string[]? flagScope;

    // ---- B17: rapor işlemlerinde yetki raporun DÖNEMİNDEKİ ilişkiye göre — kurallar ReportAccess'te ----
    private static DateOnly ReportFrom(EmissionReport r) => ReportAccess.ReportFrom(r);
    private static DateOnly ReportTo(EmissionReport r) => ReportAccess.ReportTo(r);
    private Task<bool> HasReportResponsibility(EmissionReport r, Guid companyId) => access.HasReportResponsibility(r, companyId);
    private Task<bool> HasReportAssignment(EmissionReport r, Guid? verifierId) => access.HasReportAssignment(r, verifierId);
    private Task<bool> ReportVerifierAccredited(EmissionReport r, Guid accountId) => access.ReportVerifierAccredited(r, accountId);

    private Task<bool> HasActiveResponsibility(Guid shipId, Guid companyId, Regime regime) => access.HasActiveResponsibility(shipId, companyId, regime);
    private Task<bool> AssignedVerifierAccredited(Guid shipId, Regime regime, Guid accountId) => access.AssignedVerifierAccredited(shipId, regime, accountId);
    private Task<bool> HasActiveAssignment(Guid shipId, Regime regime, Guid? verifierId) => access.HasActiveAssignment(shipId, regime, verifierId);
    internal static Task<int> LockShipForReportChangesAsync(MrvTrDbContext db, Guid shipId, CancellationToken token) =>
        ReportAccess.LockShipForReportChangesAsync(db, shipId, token);

    private static EmissionReportEvent Event(EmissionReport r, EmissionReportStatus from, EmissionReportStatus to,
        ErTrigger trigger, string step, Organization actor, ApplicationUser user, bool rejected, string? note) =>
        ReportTransitionService.Event(r, from, to, trigger, step, actor, user, rejected, note);

    private Task<string> SnapshotAsync(EmissionReport r) => reportContent.SnapshotAsync(r);

    /// <summary>Raporun güncel içeriği, sürüm belgesiyle aynı biçimde (resmî PDF çıktısı için).</summary>
    [HttpGet("{id:guid}/document")]
    public async Task<IActionResult> CurrentDocument(Guid id)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await queries.DocumentAsync(actor, id)).ToHttpAsync(this, json => Task.FromResult<IActionResult>(Content(json, "application/json")));
    }

    /// <summary>B1: belge sürümünün / geçişin saklanan içeriği (rapor görünürlüğüne bağlı).</summary>
    [HttpGet("{id:guid}/versions/{eventId:guid}")]
    public async Task<IActionResult> VersionSnapshot(Guid id, Guid eventId)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await queries.VersionSnapshotAsync(actor, id, eventId)).ToHttpAsync(this, json => Task.FromResult<IActionResult>(Content(json, "application/json")));
    }

    private Task<(string? reason, decimal? current)> StaleAsync(EmissionReport r, CancellationToken token = default) =>
        reportContent.StaleAsync(r, token);
    private Task<decimal?> AnnualTotalAsync(Guid shipId, Guid companyId, int period, CancellationToken token) =>
        reportContent.AnnualTotalAsync(shipId, companyId, period, token);

    /// <summary>B25: şirket, Taslak / Düzeltme istendi durumundaki raporun toplamını güncel veriden yeniden hesaplatır.</summary>
    [HttpPost("{id:guid}/recalculate")]
    public async Task<IActionResult> Recalculate(Guid id, CancellationToken token)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await commands.RecalculateAsync(actor, id, token)).ToHttpAsync(this, async r => Ok(await DetailAsync(r.Id, user!, org!)));
    }

    // ===================== S1: Oluşturma =====================
    /// <summary>S1 — yeni ER (Taslak, revizyon 1).</summary>
    [HttpPost]
    public async Task<IActionResult> Create(CreateReportCommand req, CancellationToken token)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await commands.CreateAsync(actor, req, token)).ToHttpAsync(this, async c =>
            Created($"/api/emission-reports/{c.Report.Id}", await DetailAsync(c.Report.Id, user!, org!, c.AnnualFigures)));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken token)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await commands.DeleteAsync(actor, id, token)).ToHttpAsync(this, _ => Task.FromResult<IActionResult>(NoContent()));
    }

    /// <summary>THETIS "Generate FEU RP / ER document version": durumu değiştirmeden belge sürümü olayı ekler.</summary>
    [HttpPost("{id:guid}/versions")]
    public async Task<IActionResult> GenerateVersion(Guid id, VersionRequest req, CancellationToken token)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await commands.GenerateVersionAsync(actor, id, req.Observations, token)).ToHttpAsync(this, async r => Ok(await DetailAsync(r.Id, user!, org!)));
    }

    /// <summary>FuelEU rapor içeriği (yalnız düzenlenebilir raporda, raporu veren şirket). En fazla 4 MB JSON nesnesi.</summary>
    [HttpPut("{id:guid}/content")]
    public async Task<IActionResult> SaveContent(Guid id, [FromBody] System.Text.Json.JsonElement content, CancellationToken token)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await commands.SaveContentAsync(actor, id, content, token)).ToHttpAsync(this, saved => Task.FromResult<IActionResult>(Ok(new { content = saved })));
    }

    // ---- Ölçüm ekipmanı ve emisyon kaynağı tabloları — ReportTables ----
    [HttpPost("{id:guid}/equipment")]
    public Task<IActionResult> AddEquipment(Guid id, MeasurementEquipmentInput input, CancellationToken token) => Equipment(id, null, input, token);

    [HttpPut("{id:guid}/equipment/{equipmentId:guid}")]
    public Task<IActionResult> EditEquipment(Guid id, Guid equipmentId, MeasurementEquipmentInput input, CancellationToken token) => Equipment(id, equipmentId, input, token);

    [HttpDelete("{id:guid}/equipment/{equipmentId:guid}")]
    public Task<IActionResult> DeleteEquipment(Guid id, Guid equipmentId, CancellationToken token) => Equipment(id, equipmentId, null, token);

    [HttpPost("{id:guid}/sources")]
    public Task<IActionResult> AddSource(Guid id, EmissionSourceInput input, CancellationToken token) => Sources(id, null, input, token);

    [HttpPut("{id:guid}/sources/{sourceId:guid}")]
    public Task<IActionResult> EditSource(Guid id, Guid sourceId, EmissionSourceInput input, CancellationToken token) => Sources(id, sourceId, input, token);

    [HttpDelete("{id:guid}/sources/{sourceId:guid}")]
    public Task<IActionResult> DeleteSource(Guid id, Guid sourceId, CancellationToken token) => Sources(id, sourceId, null, token);

    [HttpPost("{id:guid}/equipment/load-from-mp")]
    public async Task<IActionResult> LoadEquipmentFromPlan(Guid id, CancellationToken token)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await tables.LoadFromPlanAsync(actor, id, token)).ToHttpAsync(this, t => Task.FromResult<IActionResult>(Ok(t)));
    }

    private async Task<IActionResult> Equipment(Guid id, Guid? itemId, MeasurementEquipmentInput? input, CancellationToken token)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await tables.ChangeEquipmentAsync(actor, id, itemId, input, token)).ToHttpAsync(this, t => Task.FromResult<IActionResult>(Ok(t)));
    }

    private async Task<IActionResult> Sources(Guid id, Guid? itemId, EmissionSourceInput? input, CancellationToken token)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await tables.ChangeSourcesAsync(actor, id, itemId, input, token)).ToHttpAsync(this, t => Task.FromResult<IActionResult>(Ok(t)));
    }

    // ===================== S2–S14: Durum geçişleri =====================
    /// <summary>Rapor durum geçişi — kurallar ReportTransitionService'te; burada yalnız HTTP çevirisi.</summary>
    [HttpPost("{id:guid}/transition")]
    public async Task<IActionResult> Transition(Guid id, TransitionRequest req)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return error;
        var result = await transitions.TransitionAsync(actor, id, req.Trigger, req.Note);
        return await result.ToHttpAsync(this, async report => Ok(await DetailAsync(report.Id, user!, org!)));
    }

    // ===================== Görüntüleme (rol-süzülü) — ReportQueries =====================
    [HttpGet]
    [ProducesResponseType<MrvTr.Application.Reports.ReportList>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List()
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return Ok(await queries.ListAsync(actor));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<MrvTr.Application.Reports.ReportDetail>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await queries.GetAsync(actor, id)).ToHttpAsync(this, detail => Task.FromResult<IActionResult>(Ok(detail)));
    }

    private IQueryable<EmissionReport> Visible(IQueryable<EmissionReport> q, Organization org) => access.Visible(q, org, flagScope);

    /// <summary>Rapor detayı (aktör: isteği yapan). Görünürlüğü çağıran denetler.</summary>
    private Task<ReportDetail?> DetailAsync(Guid id, ApplicationUser user, Organization org, AnnualReportFigures? annualFigures = null) =>
        queries.DetailAsync(id, new Actor(user, org, flagScope), annualFigures);
}
