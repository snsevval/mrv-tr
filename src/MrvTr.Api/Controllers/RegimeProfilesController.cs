using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Api.Services;
using MrvTr.Application.Administration;
using MrvTr.Domain;

namespace MrvTr.Api.Controllers;

/// <summary>
/// Kural profilleri (rejim profili sürümleri; rapor Ek A.5): okuma herkese (onaylı sürümler), taslak / onay / karşılaştırma / etki
/// listesi sistem yönetimine. Hazırlayan kendi sürümünü onaylayamaz (403). Kurallar RegimeProfileService'te.
/// </summary>
[ApiController]
[Authorize]
public class RegimeProfilesController(ActorResolver actors, RegimeProfileService service) : ControllerBase
{
    [HttpGet("api/regime-profiles")]
    public Task<ActionResult<RegimeProfileList>> List(Regime? regime, CancellationToken token) =>
        this.Typed(actors, a => service.ListAsync(a, regime, token));

    /// <summary>Bir tarihte yürürlükteki sürüm ve değerleri (ekranların hesap değerleri buradan; tarih verilmezse bugün).</summary>
    [HttpGet("api/regime-profiles/in-force")]
    public Task<ActionResult<RegimeProfileDetail>> InForce(Regime regime, DateOnly? date, CancellationToken token) =>
        this.Typed(actors, a => service.InForceAsync(a, regime, date, token));

    [HttpGet("api/regime-profiles/{id:guid}")]
    public Task<ActionResult<RegimeProfileDetail>> Get(Guid id, CancellationToken token) =>
        this.Typed(actors, a => service.GetAsync(a, id, token));

    /// <summary>Yeni taslak: bugün yürürlükteki sürümden kopyalanır.</summary>
    [HttpPost("api/admin/regime-profiles")]
    public Task<ActionResult<RegimeProfileDetail>> Create(CreateProfileRequest req, CancellationToken token) =>
        this.Typed(actors, a => service.CreateDraftAsync(a, req, token));

    [HttpPut("api/admin/regime-profiles/{id:guid}")]
    public Task<ActionResult<RegimeProfileDetail>> Update(Guid id, RegimeProfileUpdate req, CancellationToken token) =>
        this.Typed(actors, a => service.UpdateDraftAsync(a, id, req, token));

    [HttpPost("api/admin/regime-profiles/{id:guid}/submit")]
    public Task<ActionResult<RegimeProfileDetail>> Submit(Guid id, CancellationToken token) =>
        this.Typed(actors, a => service.SubmitAsync(a, id, token));

    [HttpPost("api/admin/regime-profiles/{id:guid}/approve")]
    public Task<ActionResult<RegimeProfileDetail>> Approve(Guid id, CancellationToken token) =>
        this.Typed(actors, a => service.ApproveAsync(a, id, token));

    [HttpPost("api/admin/regime-profiles/{id:guid}/reject")]
    public Task<ActionResult<RegimeProfileDetail>> Reject(Guid id, RejectProfileRequest req, CancellationToken token) =>
        this.Typed(actors, a => service.RejectAsync(a, id, req, token));

    /// <summary>Önceki sürümle karşılaştırma (yalnız değişen değerler).</summary>
    [HttpGet("api/admin/regime-profiles/{id:guid}/diff")]
    public Task<ActionResult<ProfileDiff>> Diff(Guid id, CancellationToken token) =>
        this.Typed(actors, a => service.DiffAsync(a, id, token));

    /// <summary>Sürüm yürürlüğe girerse etkilenecek seferler ve raporlar.</summary>
    [HttpGet("api/admin/regime-profiles/{id:guid}/impact")]
    public Task<ActionResult<ProfileImpact>> Impact(Guid id, CancellationToken token) =>
        this.Typed(actors, a => service.ImpactAsync(a, id, token));
}
