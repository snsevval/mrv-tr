using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Common;
using MrvTr.Domain;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Reports;

public sealed record FindingRequest(FindingType? Finding, string? RegulationReference, FindingStatus? Status, string? Description);

public sealed record FindingView(Guid Id, int Number, string Finding, string? RegulationReference, string Status, string Description,
    DateTime ReportedAt, string ReportedBy, DateTime? EditedAt, string? EditedBy)
{
    public static FindingView From(ReportFinding f) => new(f.Id, f.Number, f.Finding.ToString(), f.RegulationReference,
        f.Status.ToString(), f.Description, f.ReportedAt, f.ReportedBy, f.EditedAt, f.EditedBy);
}

public sealed record FindingList(IEnumerable<FindingView> Findings);

/// <summary>
/// THETIS "Misstatements or Non-conformities": rapora erişen şirket ve atanmış doğrulayıcı ekler / düzenler;
/// idare sunulmuş raporda okur.
/// </summary>
public sealed class ReportFindings(MrvTrDbContext db, ReportAccess access)
{
    public async Task<Result<FindingList>> ListAsync(Actor actor, Guid id)
    {
        // İdare, kendisine sunulmuş raporun bulgularını salt okunur görür (ekleme / düzenleme şirket ve doğrulayıcıda)
        if (!await access.Visible(db.EmissionReports, actor).AnyAsync(r => r.Id == id)) return Error.NotFound();
        var list = await db.ReportFindings.Where(f => f.ReportId == id).OrderByDescending(f => f.ReportedAt).ToListAsync();
        return new FindingList(list.Select(FindingView.From).ToList());
    }

    public async Task<Result<FindingView>> AddAsync(Actor actor, Guid id, FindingRequest req)
    {
        if (await WriterAsync(actor, id) is { } denied) return denied;
        if (Validate(req) is { } bad) return bad;
        var number = (await db.ReportFindings.Where(f => f.ReportId == id).MaxAsync(f => (int?)f.Number) ?? 0) + 1;
        var f = new ReportFinding
        {
            ReportId = id, Number = number, Finding = req.Finding!.Value, Status = req.Status!.Value,
            RegulationReference = string.IsNullOrWhiteSpace(req.RegulationReference) ? null : req.RegulationReference.Trim(),
            Description = req.Description!.Trim(), ReportedBy = Who(actor),
        };
        db.ReportFindings.Add(f);
        await db.SaveChangesAsync();
        return FindingView.From(f);
    }

    public async Task<Result<FindingView>> UpdateAsync(Actor actor, Guid id, Guid findingId, FindingRequest req)
    {
        if (await WriterAsync(actor, id) is { } denied) return denied;
        var f = await db.ReportFindings.FirstOrDefaultAsync(x => x.Id == findingId && x.ReportId == id);
        if (f is null) return Error.NotFound();
        if (Validate(req) is { } bad) return bad;
        f.Finding = req.Finding!.Value; f.Status = req.Status!.Value; f.Description = req.Description!.Trim();
        f.RegulationReference = string.IsNullOrWhiteSpace(req.RegulationReference) ? null : req.RegulationReference.Trim();
        f.EditedAt = DateTime.UtcNow; f.EditedBy = Who(actor);
        await db.SaveChangesAsync();
        return FindingView.From(f);
    }

    private static string Who(Actor actor) =>
        string.IsNullOrWhiteSpace(actor.User.FullName) ? actor.User.UserName ?? "" : actor.User.FullName;

    /// <summary>Yazabilen: raporu gören şirket ya da doğrulayıcı (salt okuyucu değil).</summary>
    private async Task<Error?> WriterAsync(Actor actor, Guid id)
    {
        if (actor.IsReadOnly) return Error.Forbidden();
        if (actor.OrganizationType is not (OrganizationType.Sirket or OrganizationType.Dogrulayici)
            || !await access.Visible(db.EmissionReports, actor).AnyAsync(r => r.Id == id)) return Error.NotFound();
        return null;
    }

    private static Error? Validate(FindingRequest req)
    {
        var missing = new List<string>();
        if (req.Finding is null || !Enum.IsDefined(req.Finding.Value)) missing.Add("Finding");
        if (req.Status is null || !Enum.IsDefined(req.Status.Value)) missing.Add("Status");
        if (string.IsNullOrWhiteSpace(req.Description)) missing.Add("Description");
        if (missing.Count > 0) return Error.Invalid($"Please fill in the mandatory fields: {string.Join(", ", missing)}.");
        if ((req.RegulationReference ?? "").Length > 200 || req.Description!.Length > 4000)
            return Error.Invalid("One or more fields are too long.");
        return null;
    }
}
