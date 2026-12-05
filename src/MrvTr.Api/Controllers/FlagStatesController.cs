using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Api.Services;
using MrvTr.Application.Common;
using MrvTr.Application.Administration;
using static MrvTr.Application.Administration.FlagStateService;

namespace MrvTr.Api.Controllers;

/// <summary>
/// THETIS Flag State kaydı: aktivasyondan sonra sistem yöneticisi, kaydolanın bayrak devleti adına yasal yetkisini
/// (yetkili makamlara danışarak) onaylar; onay e-postası "artık giriş yapabilirsiniz" der.
/// </summary>
[ApiController]
[Authorize]
[Route("api/admin/flag-states")]
public class FlagStatesController(ActorResolver actors, FlagStateService service) : ControllerBase
{
    private async Task<IActionResult> Run(Func<Actor, Task<Result<object>>> action)
    {
        var (actor, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return error;
        return (await action(actor!)).ToHttp(this);
    }

    [HttpGet]
    public Task<IActionResult> List() => Run(a => service.List(a));

    [HttpPost("{id:guid}/confirm")]
    public Task<IActionResult> Confirm(Guid id) => Run(a => service.Confirm(a, id));

    [HttpPost("{id:guid}/reject")]
    public Task<IActionResult> Reject(Guid id) => Run(a => service.Reject(a, id));

    [HttpPost("{id:guid}/suspend")]
    public Task<IActionResult> Suspend(Guid id) => Run(a => service.Suspend(a, id));

    [HttpPost("{id:guid}/reactivate")]
    public Task<IActionResult> Reactivate(Guid id) => Run(a => service.Reactivate(a, id));
}
