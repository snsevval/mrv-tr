using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Api.Services;
using MrvTr.Application.Common;
using MrvTr.Application.Administration;
using static MrvTr.Application.Administration.MessageService;

namespace MrvTr.Api.Controllers;

/// <summary>
/// H19 / H67: kullanıcının mesaj panosu (Message Boards) ve uyarı geçmişi (Alert history); sistem yöneticisi duyuruları.
/// Her kullanıcı yalnız kendi mesajlarını görür ve kapatır.
/// </summary>
[ApiController]
[Authorize]
public class MessagesController(ActorResolver actors, MessageService service) : ControllerBase
{
    private async Task<IActionResult> Run(Func<Actor, Task<Result<object>>> action)
    {
        var (actor, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return error;
        return (await action(actor!)).ToHttp(this);
    }

    [HttpGet("api/messages")]
    public Task<ActionResult<MessageBoardView>> Mine() => this.Typed(actors, service.Mine);

    [HttpPost("api/messages/dismiss")]
    public Task<IActionResult> Dismiss(DismissRequest req) => Run(a => service.Dismiss(a, req));

    [HttpGet("api/admin/announcements")]
    public Task<IActionResult> Announcements() => Run(a => service.Announcements(a));

    [HttpPost("api/admin/announcements")]
    public Task<IActionResult> Announce(AnnouncementRequest req) => Run(a => service.Announce(a, req));
}
