using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Api.Services;
using MrvTr.Application.Common;
using MrvTr.Application.Fleet;

namespace MrvTr.Api.Controllers;

/// <summary>Liman sözlüğü (UN/LOCODE): sefer formunda ülke ve liman seçimi. Oturum açmış herkes okur; kurallar PortCatalog'da.</summary>
[Authorize]
[ApiController]
[Route("api/ports")]
public class PortsController(ActorResolver actors, PortCatalog ports) : ControllerBase
{
    /// <summary>Liman arama: koda ya da ada göre (en çok 30); <c>country</c> verilirse yalnız o ülke.</summary>
    [HttpGet]
    public Task<ActionResult<PortList>> Search(string? q, string? country, CancellationToken token) =>
        this.Typed(actors, async _ => Result<PortList>.Success(await ports.SearchAsync(q, country, token)));

    /// <summary>Limanı olan ülkeler (AEA üyeliğiyle).</summary>
    [HttpGet("countries")]
    public Task<ActionResult<CountryList>> Countries(CancellationToken token) =>
        this.Typed(actors, async _ => Result<CountryList>.Success(await ports.CountriesAsync(token)));

    /// <summary>İki limandan seferin kapsam kategorisi (AB içi / AB'den çıkış / AB'ye giriş / kapsam dışı).</summary>
    [HttpGet("scope")]
    public Task<ActionResult<VoyageScope>> Scope(string? departure, string? arrival, CancellationToken token) =>
        this.Typed(actors, _ => ports.ScopeAsync(departure, arrival, token));

    [HttpGet("{locode}")]
    public Task<ActionResult<PortView>> Get(string locode, CancellationToken token) =>
        this.Typed(actors, _ => ports.GetAsync(locode, token));
}
