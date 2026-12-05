using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Api.Services;
using MrvTr.Application.Common;
using MrvTr.Application.Configuration;
using static MrvTr.Application.Configuration.DocumentService;

namespace MrvTr.Api.Controllers;

/// <summary>
/// Belgeler (Config › Companies › Documents, Config › Verifiers › Documents): dosya sunucuda saklanır, en fazla 10 MB.
/// Sahip: "company" + şirket Ref'i (şirket hesabı) · "verifier" + doğrulayıcı kurum Id'si (doğrulayıcı hesabı).
/// </summary>
[ApiController]
[Authorize]
[Route("api/documents")]
public class DocumentsController(ActorResolver actors, DocumentService service) : ControllerBase
{
    private async Task<IActionResult> Run(Func<Actor, Task<Result<object>>> action)
    {
        var (actor, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return error;
        return (await action(actor!)).ToHttp(this);
    }

    [HttpGet]
    public Task<IActionResult> List([FromQuery] string ownerType, [FromQuery] string owner) => Run(a => service.List(a, ownerType, owner));

    [HttpPost]
    [RequestSizeLimit(DocumentService.MaxSize + 1024 * 1024)]
    public Task<IActionResult> Upload([FromForm] string ownerType, [FromForm] string owner, IFormFile? file) => Run(a => service.Upload(a, ownerType, owner, file is null ? null : new IncomingFile(file.FileName, file.ContentType, file.Length, file.OpenReadStream)));

    [HttpGet("{id:guid}")]
    public Task<IActionResult> Download(Guid id) => Run(a => service.Download(a, id));

    [HttpDelete("{id:guid}")]
    public Task<IActionResult> Delete(Guid id) => Run(a => service.Delete(a, id));
}
