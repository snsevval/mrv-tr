using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Application.Reports;

namespace MrvTr.Api.Controllers;

/// <summary>THETIS FuelEU "Energy GHG Intensity" sekmesi ve ICB belge sürümü — kurallar ReportIcb'de.</summary>
public partial class EmissionReportsController
{
    /// <summary>FEU raporunda bir işlem yapıldı: mevcut ICB'ler geçersiz (THETIS).</summary>
    internal static Task InvalidateIcbAsync(Infrastructure.Persistence.MrvTrDbContext db, Guid reportId) => ReportAccess.InvalidateIcbAsync(db, reportId);

    [HttpGet("{id:guid}/icb")]
    public async Task<IActionResult> Icb(Guid id, [FromServices] ReportIcb icb)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await icb.GetAsync(actor, id)).ToHttpAsync(this, r => Task.FromResult<IActionResult>(Ok(r)));
    }

    [HttpPut("{id:guid}/icb-inputs")]
    public async Task<IActionResult> SaveIcbInputs(Guid id, IcbInputs req, [FromServices] ReportIcb icb)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await icb.SaveInputsAsync(actor, id, req)).ToHttpAsync(this, r => Task.FromResult<IActionResult>(Ok(r)));
    }

    [HttpDelete("{id:guid}/icb-inputs")]
    public async Task<IActionResult> ResetIcbInputs(Guid id, [FromServices] ReportIcb icb)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await icb.ResetInputsAsync(actor, id)).ToHttpAsync(this, _ => Task.FromResult<IActionResult>(NoContent()));
    }

    [HttpPost("{id:guid}/icb")]
    public async Task<IActionResult> GenerateIcb(Guid id, IcbGenerateRequest req, [FromServices] ReportIcb icb)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await icb.GenerateAsync(actor, id, req)).ToHttpAsync(this, r => Task.FromResult<IActionResult>(Ok(r)));
    }
}
