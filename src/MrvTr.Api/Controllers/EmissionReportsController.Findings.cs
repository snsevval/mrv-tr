using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Domain.Reporting;

namespace MrvTr.Api.Controllers;

/// <summary>THETIS "Misstatements or Non-conformities" sekmesi: rapora erişen şirket ve atanmış doğrulayıcı ekler / düzenler; idare sunulmuş raporda okur.</summary>
public partial class EmissionReportsController
{
    public record FindingRequest(FindingType? Finding, string? RegulationReference, FindingStatus? Status, string? Description);

    private static object FindingDto(ReportFinding f) => new
    {
        f.Id, f.Number, finding = f.Finding.ToString(), f.RegulationReference, status = f.Status.ToString(), f.Description,
        f.ReportedAt, f.ReportedBy, f.EditedAt, f.EditedBy,
    };

    [HttpGet("{id:guid}/findings")]
    public async Task<IActionResult> Findings(Guid id)
    {
        var (_, org, error) = await ActorAsync();
        if (error is not null) return error;
        // İdare, kendisine sunulmuş raporun bulgularını salt okunur görür (ekleme / düzenleme şirket ve doğrulayıcıda)
        if (!await Visible(db.EmissionReports, org!).AnyAsync(r => r.Id == id)) return NotFound();
        var list = await db.ReportFindings.Where(f => f.ReportId == id).OrderByDescending(f => f.ReportedAt).ToListAsync();
        return Ok(new { findings = list.Select(FindingDto) });
    }

    private IActionResult? ValidateFinding(FindingRequest req)
    {
        var missing = new List<string>();
        if (req.Finding is null || !Enum.IsDefined(req.Finding.Value)) missing.Add("Finding");
        if (req.Status is null || !Enum.IsDefined(req.Status.Value)) missing.Add("Status");
        if (string.IsNullOrWhiteSpace(req.Description)) missing.Add("Description");
        if (missing.Count > 0) return UnprocessableEntity(new { message = $"Please fill in the mandatory fields: {string.Join(", ", missing)}." });
        if ((req.RegulationReference ?? "").Length > 200 || req.Description!.Length > 4000)
            return UnprocessableEntity(new { message = "One or more fields are too long." });
        return null;
    }

    private async Task<(Domain.Organization? org, string user, IActionResult? error)> FindingActorAsync(Guid id)
    {
        var (user, org, error) = await ActorAsync();
        if (error is not null) return (null, "", error);
        if (user!.Role == OrgRole.SaltOkuyucu) return (null, "", Forbid());
        if (org!.Type is not (OrganizationType.Sirket or OrganizationType.Dogrulayici)
            || !await Visible(db.EmissionReports, org).AnyAsync(r => r.Id == id)) return (null, "", NotFound());
        return (org, string.IsNullOrWhiteSpace(user.FullName) ? user.UserName ?? "" : user.FullName, null);
    }

    [HttpPost("{id:guid}/findings")]
    public async Task<IActionResult> AddFinding(Guid id, FindingRequest req)
    {
        var (_, who, error) = await FindingActorAsync(id);
        if (error is not null) return error;
        if (ValidateFinding(req) is { } bad) return bad;
        var number = (await db.ReportFindings.Where(f => f.ReportId == id).MaxAsync(f => (int?)f.Number) ?? 0) + 1;
        var f = new ReportFinding
        {
            ReportId = id, Number = number, Finding = req.Finding!.Value, Status = req.Status!.Value,
            RegulationReference = string.IsNullOrWhiteSpace(req.RegulationReference) ? null : req.RegulationReference.Trim(),
            Description = req.Description!.Trim(), ReportedBy = who,
        };
        db.ReportFindings.Add(f);
        await db.SaveChangesAsync();
        return Ok(FindingDto(f));
    }

    [HttpPut("{id:guid}/findings/{findingId:guid}")]
    public async Task<IActionResult> UpdateFinding(Guid id, Guid findingId, FindingRequest req)
    {
        var (_, who, error) = await FindingActorAsync(id);
        if (error is not null) return error;
        var f = await db.ReportFindings.FirstOrDefaultAsync(x => x.Id == findingId && x.ReportId == id);
        if (f is null) return NotFound();
        if (ValidateFinding(req) is { } bad) return bad;
        f.Finding = req.Finding!.Value; f.Status = req.Status!.Value; f.Description = req.Description!.Trim();
        f.RegulationReference = string.IsNullOrWhiteSpace(req.RegulationReference) ? null : req.RegulationReference.Trim();
        f.EditedAt = DateTime.UtcNow; f.EditedBy = who;
        await db.SaveChangesAsync();
        return Ok(FindingDto(f));
    }
}
