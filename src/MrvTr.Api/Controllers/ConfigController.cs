using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Api.Services;
using MrvTr.Application.Common;
using MrvTr.Application.Configuration;
using static MrvTr.Application.Configuration.ConfigService;

namespace MrvTr.Api.Controllers;

/// <summary>
/// Config > Users (THETIS): kendi kaydolmuş (kurum yöneticisi) kullanıcı, kurumu adına çalışacak
/// "created user" ekler. Ek profil alanları şema değişmeden Identity claim'lerinde tutulur.
/// </summary>
[ApiController]
[Authorize]
[Route("api/config")]
public class ConfigController(ActorResolver actors, ConfigService service) : ControllerBase
{
    private async Task<IActionResult> Run(Func<Actor, Task<Result<object>>> action)
    {
        var (actor, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return error;
        return (await action(actor!)).ToHttp(this);
    }

    [HttpGet("verifiers")]
    public Task<IActionResult> Verifiers() => Run(a => service.Verifiers(a));

    [HttpPost("verifiers")]
    public Task<IActionResult> AddVerifier(VerifierDetailsRequest req) => Run(a => service.AddVerifier(a, req));

    [HttpPut("verifiers/{id:guid}")]
    public Task<IActionResult> SaveVerifier(Guid id, VerifierDetailsRequest req) => Run(a => service.SaveVerifier(a, id, req));

    [HttpGet("users")]
    public Task<IActionResult> Users() => Run(a => service.Users(a));

    [HttpPost("users")]
    public Task<IActionResult> AddUser(AddUserRequest req) => Run(a => service.AddUser(a, req));

    [HttpPost("users/{id}/deactivate")]
    public Task<IActionResult> DeactivateUser(string id) => Run(a => service.DeactivateUser(a, id));

    [HttpPost("users/{id}/reactivate")]
    public Task<IActionResult> ReactivateUser(string id) => Run(a => service.ReactivateUser(a, id));

    [HttpPut("users/{id}")]
    public Task<IActionResult> UpdateUser(string id, UpdateUserRequest req) => Run(a => service.UpdateUser(a, id, req));
}
