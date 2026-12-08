using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Api.Services;
using MrvTr.Application.Common;
using MrvTr.Application.Fleet;
using static MrvTr.Application.Fleet.ShipQueryService;

namespace MrvTr.Api.Controllers;

/// <summary>
/// Gemi listesi — SUNUCU TARAFINDA kuruma/ilişkiye göre süzülür (rapor Böl.16.8, YG-006/060):
///  • Şirket  → yalnız sorumluluk dönemi olan gemiler
///  • Doğrulayıcı → yalnız atandığı gemiler
///  • Yetkili idare → yalnız kendisine sunulmuş rapor ya da plan olan gemiler (Tablo 42); bayrak devleti hesabı bayrağını
///      taşıyan gemiler
///  • Sistem yönetimi → iş verisi görmez (YG-007)
/// Arayüz gizlemesine güvenilmez; yetkisiz veri hiç dönmez.
/// </summary>
[Authorize]
[ApiController]
[Route("api/ships")]
public class ShipsController(ActorResolver actors, ShipQueryService service) : ControllerBase
{
    private async Task<IActionResult> Run(Func<Actor, Task<Result<object>>> action)
    {
        var (actor, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return error;
        return (await action(actor!)).ToHttp(this);
    }

    [HttpGet]
    public Task<IActionResult> GetVisible() => Run(a => service.GetVisible(a));
}
