using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Api.Services;
using MrvTr.Application.Common;
using MrvTr.Application.Configuration;
using static MrvTr.Application.Configuration.AccreditationService;

namespace MrvTr.Api.Controllers;

/// <summary>
/// THETIS akreditasyon: doğrulayıcı Config › Verifiers › Edit › Accreditations'ta kaydı girer
/// (Save and notify / Save without notifying); sistem yöneticisi durumu belirler (Accredited, Pending, …).
/// </summary>
[ApiController]
[Authorize]
public class AccreditationsController(ActorResolver actors, AccreditationService service) : ControllerBase
{
    private async Task<IActionResult> Run(Func<Actor, Task<Result<object>>> action)
    {
        var (actor, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return error;
        return (await action(actor!)).ToHttp(this);
    }

    [HttpGet("api/config/verifiers/{verifierId:guid}/accreditations")]
    public Task<IActionResult> List(Guid verifierId) => Run(a => service.List(a, verifierId));

    [HttpPost("api/config/verifiers/{verifierId:guid}/accreditations")]
    public Task<IActionResult> Add(Guid verifierId, AccreditationRequest req) => Run(a => service.Add(a, verifierId, req));

    [HttpPut("api/config/verifiers/{verifierId:guid}/accreditations/{id:guid}")]
    public Task<IActionResult> Update(Guid verifierId, Guid id, AccreditationRequest req) => Run(a => service.Update(a, verifierId, id, req));

    [HttpPost("api/config/verifiers/{verifierId:guid}/accreditations/{id:guid}/deactivate")]
    public Task<IActionResult> Deactivate(Guid verifierId, Guid id) => Run(a => service.Deactivate(a, verifierId, id));

    [HttpPost("api/config/verifiers/{verifierId:guid}/accreditations/{id:guid}/reactivate")]
    public Task<IActionResult> Reactivate(Guid verifierId, Guid id) => Run(a => service.Reactivate(a, verifierId, id));

    [HttpGet("api/admin/accreditations")]
    public Task<IActionResult> AdminList() => Run(a => service.AdminList(a));

    [HttpPut("api/admin/accreditations/{id:guid}/status")]
    public Task<IActionResult> SetStatus(Guid id, StatusRequest req) => Run(a => service.SetStatus(a, id, req));
}
