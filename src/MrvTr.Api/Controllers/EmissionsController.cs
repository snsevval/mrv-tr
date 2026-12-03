using MrvTr.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Domain.Emissions;

namespace MrvTr.Api.Controllers;

/// <summary>
/// Durumsuz emisyon hesap ucu (rapor Böl.4). Yakıt satırlarından MRV/ETS/DCS sonucu döner;
/// kayıt tutmaz (what-if hesap makinesi). Gerçek kayıt için /api/fleet/.../voyages kullanılır.
/// </summary>
[Authorize]
[ApiController]
[Route("api/emissions")]
public class EmissionsController : ControllerBase
{
    public record FuelLineRequest(string FuelKey, decimal Mass, string? Machine, string? Category, bool RedII);
    public record ComputeRequest(List<FuelLineRequest> Fuels, int EtsYear, bool IceClass);

    [HttpPost("compute")]
    public IActionResult Compute(ComputeRequest req)
    {
        if (req.Fuels is null || req.Fuels.Count == 0)
            return BadRequest(new { message = "At least one fuel line is required." });
        foreach (var f in req.Fuels)
            if (!EmissionCalculator.Factors.ContainsKey(f.FuelKey))
                return UnprocessableEntity(new { message = $"Unknown fuel type: {f.FuelKey}" });

        var lines = req.Fuels.Select(f => new FuelLine(
            f.FuelKey, f.Mass,
            string.IsNullOrWhiteSpace(f.Machine) ? "Not applicable" : f.Machine!,
            string.IsNullOrWhiteSpace(f.Category) ? "EU–EU" : f.Category!,
            f.RedII)).ToList();

        var year = req.EtsYear == 0 ? TurkeyTime.Today.Year : req.EtsYear;
        return Ok(new
        {
            mrv = EmissionCalculator.MrvTotalCo2e(lines),       // tüm gazlar, CO₂e
            ets = EmissionCalculator.EtsTotalCo2(lines, year, req.IceClass), // kapsam + kademe + buz
            dcs = EmissionCalculator.DcsTotalCo2(lines),        // yalnız CO₂
        });
    }
}
