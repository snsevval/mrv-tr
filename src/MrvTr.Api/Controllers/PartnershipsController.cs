using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Api.Services;
using MrvTr.Application.Common;
using MrvTr.Application.Partnerships;
using static MrvTr.Application.Partnerships.PartnershipService;

namespace MrvTr.Api.Controllers;

/// <summary>
/// Verifiers partnerships (THETIS): şirket ortaklık ister (Pending) → doğrulayıcı kabul (Established) / ret eder;
/// şirket bekleyeni geri çekebilir, kurulmuşu sonlandırabilir. Her adım "Partnership history"ye yazılır.
/// Şirket yalnız kendi isteklerini, doğrulayıcı yalnız kendisine gelenleri görür.
/// </summary>
[ApiController]
[Authorize]
[Route("api/partnerships")]
public class PartnershipsController(ActorResolver actors, PartnershipService service) : ControllerBase
{
    private async Task<IActionResult> Run(Func<Actor, Task<Result<object>>> action)
    {
        var (actor, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return error;
        return (await action(actor!)).ToHttp(this);
    }

    [HttpGet]
    public Task<IActionResult> List() => Run(a => service.List(a));

    [HttpGet("{id:guid}")]
    public Task<IActionResult> Get(Guid id) => Run(a => service.Get(a, id));

    [HttpPost]
    public Task<IActionResult> Create(RequestPartnershipRequest req) => Run(a => service.Create(a, req));

    [HttpPost("{id:guid}/revoke")]
    public Task<IActionResult> Revoke(Guid id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ObservationRequest? req) => Run(a => service.Revoke(a, id, req));

    [HttpPost("{id:guid}/reestablish")]
    public Task<IActionResult> Reestablish(Guid id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ObservationRequest? req) => Run(a => service.Reestablish(a, id, req));

    [HttpPost("{id:guid}/accept")]
    public Task<IActionResult> Accept(Guid id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ObservationRequest? req) => Run(a => service.Accept(a, id, req));

    [HttpPost("{id:guid}/reject")]
    public Task<IActionResult> Reject(Guid id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ObservationRequest? req) => Run(a => service.Reject(a, id, req));

    [HttpDelete("{id:guid}")]
    public Task<IActionResult> Cancel(Guid id) => Run(a => service.Cancel(a, id));

    [HttpPut("{id:guid}/observation")]
    public Task<IActionResult> SetObservation(Guid id, ObservationRequest req) => Run(a => service.SetObservation(a, id, req));

    [HttpPost("{id:guid}/dismiss")]
    public Task<IActionResult> Dismiss(Guid id) => Run(a => service.Dismiss(a, id));
}
