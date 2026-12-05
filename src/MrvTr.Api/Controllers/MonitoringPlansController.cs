using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Api.Services;
using MrvTr.Application.Common;
using MrvTr.Application.Plans;
using MrvTr.Application.Sources;
using MrvTr.Domain.Monitoring;
using static MrvTr.Application.Plans.MonitoringPlanService;

namespace MrvTr.Api.Controllers;

/// <summary>
/// İzleme Planı (İP) yaşam döngüsü — rapor Tablo 26, YG-021…027. Kurallar MonitoringPlanService'te; burada yalnız HTTP çevirisi.
/// </summary>
[Authorize]
[ApiController]
[Route("api/monitoring-plans")]
public class MonitoringPlansController(ActorResolver actors, MonitoringPlanService plans) : ControllerBase
{
    /// <summary>Oturumdaki kullanıcıyla işlemi çalıştırır ve sonucu HTTP'ye çevirir.</summary>
    private async Task<IActionResult> Run(Func<Actor, Task<Result<object>>> action)
    {
        var (actor, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return error;
        return await (await action(actor!)).ToHttpAsync(this, value => Task.FromResult<IActionResult>(Ok(value)));
    }

    // ===================== Oluşturma =====================
    [HttpPost]
    public async Task<IActionResult> Create(CreatePlanRequest req)
    {
        var (actor, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return error;
        return await (await plans.Create(actor!, req)).ToHttpAsync(this,
            created => Task.FromResult<IActionResult>(Created($"/api/monitoring-plans/{created.Id}", created.Detail)));
    }

    // ===================== Ölçüm ekipmanı / emisyon kaynakları =====================
    [HttpPost("{id:guid}/equipment")]
    public Task<IActionResult> AddEquipment(Guid id, MeasurementEquipmentInput input, CancellationToken token) =>
        Run(a => plans.ChangeEquipmentAsync(a, id, null, input, token));

    [HttpPut("{id:guid}/equipment/{equipmentId:guid}")]
    public Task<IActionResult> EditEquipment(Guid id, Guid equipmentId, MeasurementEquipmentInput input, CancellationToken token) =>
        Run(a => plans.ChangeEquipmentAsync(a, id, equipmentId, input, token));

    [HttpDelete("{id:guid}/equipment/{equipmentId:guid}")]
    public Task<IActionResult> DeleteEquipment(Guid id, Guid equipmentId, CancellationToken token) =>
        Run(a => plans.ChangeEquipmentAsync(a, id, equipmentId, null, token));

    [HttpPost("{id:guid}/sources")]
    public Task<IActionResult> AddSource(Guid id, EmissionSourceInput input, CancellationToken token) =>
        Run(a => plans.ChangeSourcesAsync(a, id, null, input, token));

    [HttpPut("{id:guid}/sources/{sourceId:guid}")]
    public Task<IActionResult> EditSource(Guid id, Guid sourceId, EmissionSourceInput input, CancellationToken token) =>
        Run(a => plans.ChangeSourcesAsync(a, id, sourceId, input, token));

    [HttpDelete("{id:guid}/sources/{sourceId:guid}")]
    public Task<IActionResult> DeleteSource(Guid id, Guid sourceId, CancellationToken token) =>
        Run(a => plans.ChangeSourcesAsync(a, id, sourceId, null, token));

    // ===================== Durum geçişleri =====================
    private Task<IActionResult> Transition(Guid id, MpTrigger trigger, NoteRequest? body) =>
        Run(a => plans.TransitionAsync(a, id, trigger, body?.Note, body?.GenerateVersion == true));

    [HttpPost("{id:guid}/submit")]
    public Task<IActionResult> Submit(Guid id, NoteRequest? body) => Transition(id, MpTrigger.DogrulayiciyaGonder, body);

    [HttpPost("{id:guid}/assess")]
    public Task<IActionResult> Assess(Guid id, NoteRequest? body) => Transition(id, MpTrigger.Degerlendir, body);

    [HttpPost("{id:guid}/request-revision")]
    public Task<IActionResult> RequestRevision(Guid id, NoteRequest? body) => Transition(id, MpTrigger.RevizyonIste, body);

    [HttpPost("{id:guid}/revise")]
    public Task<IActionResult> Revise(Guid id, NoteRequest? body) => Transition(id, MpTrigger.RevizyonaAl, body);

    [HttpPost("{id:guid}/submit-to-authority")]
    public Task<IActionResult> SubmitToAuthority(Guid id, NoteRequest? body) => Transition(id, MpTrigger.IdareyeSun, body);

    /// <summary>THETIS "Revalidate": eskimiş (Outdated) plan değişiklik gerekmeden yeniden Assessed olur.</summary>
    [HttpPost("{id:guid}/revalidate")]
    public Task<IActionResult> Revalidate(Guid id, NoteRequest? body) => Transition(id, MpTrigger.YenidenDogrula, body);

    /// <summary>THETIS "Delete": taslak / revizyondaki plan silinir (Deleted; olay günlüğü korunur).</summary>
    [HttpPost("{id:guid}/delete")]
    public Task<IActionResult> Delete(Guid id, NoteRequest? body) => Transition(id, MpTrigger.Sil, body);

    // ===================== Belge sürümleri, klonlama, bölümler =====================
    [HttpPost("{id:guid}/document-versions")]
    public Task<IActionResult> GenerateDocumentVersion(Guid id, DocumentVersionRequest? body) => Run(a => plans.GenerateDocumentVersion(a, id, body));

    [HttpPut("{id:guid}/document-versions/{versionId:guid}")]
    public Task<IActionResult> EditDocumentVersion(Guid id, Guid versionId, DocumentVersionRequest body) =>
        Run(a => plans.EditDocumentVersion(a, id, versionId, body));

    [HttpDelete("{id:guid}/document-versions/{versionId:guid}")]
    public Task<IActionResult> DeleteDocumentVersion(Guid id, Guid versionId) => Run(a => plans.DeleteDocumentVersion(a, id, versionId));

    [HttpPost("{id:guid}/clone")]
    public Task<IActionResult> Clone(Guid id, CloneRequest req) => Run(a => plans.Clone(a, id, req));

    [HttpPut("{id:guid}/sections/{key}")]
    public Task<IActionResult> SaveSection(Guid id, string key, JsonElement value) => Run(a => plans.SaveSection(a, id, key, value));

    [HttpPut("{id:guid}/particulars")]
    public Task<IActionResult> EditParticulars(Guid id, ParticularsRequest body) => Run(a => plans.EditParticulars(a, id, body));

    /// <summary>THETIS C16 "Upload MP through XML".</summary>
    [HttpPost("xml")]
    [RequestSizeLimit(12_000_000)]
    public Task<IActionResult> UploadXml(XmlUploadRequest req) => Run(a => plans.UploadXml(a, req));

    // ===================== Görüntüleme (rol-süzülü) =====================
    [HttpGet]
    public Task<ActionResult<PlanList>> List() => this.Typed(actors, plans.List);

    [HttpGet("{id:guid}")]
    public Task<ActionResult<PlanDetail>> Get(Guid id) => this.Typed(actors, a => plans.Get(a, id));
}
