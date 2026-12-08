using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Api.Services;
using MrvTr.Application.Common;
using MrvTr.Application.Emissions;
using static MrvTr.Application.Emissions.EmissionService;

namespace MrvTr.Api.Controllers;

/// <summary>
/// Durumsuz emisyon hesap ucu (rapor Böl.4). Yakıt satırlarından MRV/ETS/DCS sonucu döner;
/// kayıt tutmaz (what-if hesap makinesi). Gerçek kayıt için /api/fleet/.../voyages kullanılır.
/// </summary>
[Authorize]
[ApiController]
[Route("api/emissions")]
public class EmissionsController(ActorResolver actors, EmissionService service) : ControllerBase
{
    private async Task<IActionResult> Run(Func<Actor, Task<Result<object>>> action)
    {
        var (actor, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return error;
        return (await action(actor!)).ToHttp(this);
    }

    /// <summary>Önizleme hesabı: faaliyet tarihinde yürürlükteki rejim profillerinin değerleriyle (kayıttaki hesapla aynı).</summary>
    [HttpPost("compute")]
    public Task<ActionResult<ComputeResult>> Compute(ComputeRequest req, CancellationToken token) =>
        this.Typed(actors, _ => service.Compute(req, token));
}
