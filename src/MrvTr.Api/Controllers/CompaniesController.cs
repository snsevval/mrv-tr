using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Api.Services;
using MrvTr.Application.Common;
using MrvTr.Application.Configuration;
using static MrvTr.Application.Configuration.CompanyConfigService;

namespace MrvTr.Api.Controllers;

/// <summary>
/// THETIS Config › Companies — şirket hesabının MRV şirketleri sunucuda (önceden tarayıcıda tutuluyordu).
/// Okuma: hesabın tüm kullanıcıları. Yazma: kayıtlı (self register) kullanıcı; "created user" ve salt okuyucu yazamaz.
/// </summary>
[ApiController]
[Authorize]
[Route("api/config/companies")]
public class CompaniesController(ActorResolver actors, CompanyConfigService service) : ControllerBase
{
    private async Task<IActionResult> Run(Func<Actor, Task<Result<object>>> action)
    {
        var (actor, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return error;
        return (await action(actor!)).ToHttp(this);
    }

    [HttpGet]
    public Task<IActionResult> List() => Run(a => service.List(a));

    [HttpPost]
    public Task<IActionResult> Create(CompanyRequest req) => Run(a => service.Create(a, req));

    [HttpPut("{companyRef}")]
    public Task<IActionResult> Update(string companyRef, CompanyRequest req) => Run(a => service.Update(a, companyRef, req));

    [HttpDelete("{companyRef}")]
    public Task<IActionResult> Delete(string companyRef) => Run(a => service.Delete(a, companyRef));

    [HttpPost("import")]
    public Task<IActionResult> Import(List<CompanyRequest> list) => Run(a => service.Import(a, list));
}
