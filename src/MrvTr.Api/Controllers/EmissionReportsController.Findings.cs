using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Application.Reports;

namespace MrvTr.Api.Controllers;

/// <summary>THETIS "Misstatements or Non-conformities" sekmesi — kurallar ReportFindings'te.</summary>
public partial class EmissionReportsController
{
    [HttpGet("{id:guid}/findings")]
    public async Task<IActionResult> Findings(Guid id, [FromServices] ReportFindings findings)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await findings.ListAsync(actor, id)).ToHttpAsync(this, r => Task.FromResult<IActionResult>(Ok(r)));
    }

    [HttpPost("{id:guid}/findings")]
    public async Task<IActionResult> AddFinding(Guid id, FindingRequest req, [FromServices] ReportFindings findings)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await findings.AddAsync(actor, id, req)).ToHttpAsync(this, r => Task.FromResult<IActionResult>(Ok(r)));
    }

    [HttpPut("{id:guid}/findings/{findingId:guid}")]
    public async Task<IActionResult> UpdateFinding(Guid id, Guid findingId, FindingRequest req, [FromServices] ReportFindings findings)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await findings.UpdateAsync(actor, id, findingId, req)).ToHttpAsync(this, r => Task.FromResult<IActionResult>(Ok(r)));
    }
}
