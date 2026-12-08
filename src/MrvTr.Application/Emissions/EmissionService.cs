using MrvTr.Application.Common;
using MrvTr.Application.Messaging;
using MrvTr.Infrastructure.Email;
using MrvTr.Domain;
using MrvTr.Domain.Emissions;

namespace MrvTr.Application.Emissions;

/// <summary>
/// Durumsuz emisyon hesap ucu (rapor Böl.4). Yakıt satırlarından MRV/ETS/DCS sonucu döner;
/// kayıt tutmaz (what-if hesap makinesi). Gerçek kayıt için /api/fleet/.../voyages kullanılır.
/// </summary>
public sealed class EmissionService()
{
    private static Result<object> Ok(object value) => Result<object>.Success(value);
    private static Result<object> Ok() => Result<object>.Success(Nothing.Value);
    private static Result<object> CreatedAt(string location, object body) => Result<object>.Success(new Common.CreatedAt(location, body));

    public record FuelLineRequest(string FuelKey, decimal Mass, string? Machine, string? Category, bool RedII);
    public record ComputeRequest(List<FuelLineRequest> Fuels, int EtsYear, bool IceClass);
    public Result<object> Compute(ComputeRequest req)
    {
        if (req.Fuels is null || req.Fuels.Count == 0)
            return Error.BadRequest("At least one fuel line is required.");
        foreach (var f in req.Fuels)
            if (!EmissionCalculator.Factors.ContainsKey(f.FuelKey))
                return Error.Invalid($"Unknown fuel type: {f.FuelKey}");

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
