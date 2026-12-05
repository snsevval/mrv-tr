using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Api.Services;
using MrvTr.Application.Administration;

namespace MrvTr.Api.Controllers;

/// <summary>Denetim izi sorgusu — yalnız sistem yöneticisi.</summary>
[Authorize]
[ApiController]
[Route("api/admin/audit")]
public class AuditController(ActorResolver actors, AuditQueryService audit) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Query([FromQuery] AuditQuery query)
    {
        var (actor, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return error;
        return await (await audit.QueryAsync(actor!, query)).ToHttpAsync(this, list => Task.FromResult<IActionResult>(Ok(list)));
    }
}
