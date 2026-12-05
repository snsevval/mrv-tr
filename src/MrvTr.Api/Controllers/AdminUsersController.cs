using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Api.Services;
using MrvTr.Application.Common;
using MrvTr.Application.Administration;
using static MrvTr.Application.Administration.AdminUserService;

namespace MrvTr.Api.Controllers;

/// <summary>
/// H50: sistem yöneticisinin hesap yönetimi. Bütün kullanıcıları listeler; hesabı askıya alır / yeniden etkinleştirir,
/// kilidi açar, parola sıfırlama e-postası gönderir. Her işlem gerekçesiyle değiştirilemez kayda (AccountEvents) yazılır.
/// Sistem yönetimi iş verisine (rapor, plan) dokunmaz; bayrak devleti hesaplarının yasal yetkisi Flag States ekranındadır.
/// </summary>
[ApiController]
[Authorize]
[Route("api/admin/users")]
public class AdminUsersController(ActorResolver actors, AdminUserService service, IConfiguration config) : ControllerBase
{
    private async Task<IActionResult> Run(Func<Actor, Task<Result<object>>> action)
    {
        var (actor, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return error;
        return (await action(actor!)).ToHttp(this);
    }

    [HttpGet]
    public Task<IActionResult> List() => Run(a => service.List(a));

    [HttpGet("{id}/history")]
    public Task<IActionResult> History(string id) => Run(a => service.History(a, id));

    [HttpPost("{id}/suspend")]
    public Task<IActionResult> Suspend(string id, ReasonRequest req) => Run(a => service.Suspend(a, id, req));

    [HttpPost("{id}/reactivate")]
    public Task<IActionResult> Reactivate(string id, ReasonRequest req) => Run(a => service.Reactivate(a, id, req));

    [HttpPost("{id}/unlock")]
    public Task<IActionResult> Unlock(string id) => Run(a => service.Unlock(a, id));

    [HttpPost("{id}/send-password-reset")]
    public Task<IActionResult> SendPasswordReset(string id) => Run(a => service.SendPasswordReset(a, id, PublicUrl.Resolve(Request, config)));
}
