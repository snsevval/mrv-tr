using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Application.Reports;

namespace MrvTr.Api.Controllers;

/// <summary>THETIS "Verification Report revision" — VR sürümleri ve uygunluk belgesi; kurallar ReportVerification'da.</summary>
public partial class EmissionReportsController
{
    [HttpGet("{id:guid}/verification-reports")]
    public async Task<IActionResult> VerificationReports(Guid id, [FromServices] ReportVerification vr)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await vr.OverviewAsync(actor, id)).ToHttpAsync(this, r => Task.FromResult<IActionResult>(Ok(r)));
    }

    [HttpPost("{id:guid}/verification-reports")]
    public async Task<IActionResult> GenerateVerificationReport(Guid id, VerificationReportRequest req, [FromServices] ReportVerification vr)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await vr.GenerateAsync(actor, id, req)).ToHttpAsync(this, r => Task.FromResult<IActionResult>(Ok(r)));
    }

    [HttpPut("{id:guid}/verification-reports/{vrId:guid}")]
    public async Task<IActionResult> EditVerificationReport(Guid id, Guid vrId, VerificationReportRequest req, [FromServices] ReportVerification vr)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await vr.EditAsync(actor, id, vrId, req)).ToHttpAsync(this, r => Task.FromResult<IActionResult>(Ok(r)));
    }

    [HttpDelete("{id:guid}/verification-reports/{vrId:guid}")]
    public async Task<IActionResult> DeleteVerificationReport(Guid id, Guid vrId, [FromServices] ReportVerification vr)
    {
        var (_, _, error) = await ActorAsync();
        if (error is not null) return error;
        return await (await vr.DeleteAsync(actor, id, vrId)).ToHttpAsync(this, _ => Task.FromResult<IActionResult>(NoContent()));
    }
}
