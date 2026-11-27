using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Controllers;

public record RequestPartnershipRequest(
    string CompanyRef, string CompanyName, string VerifierNumber, string VerifierName,
    string? VerifierCountry, string Accreditation, Guid? VerifierId);

/// <summary>
/// Verifiers partnerships (THETIS): şirket ortaklık ister (Pending) → doğrulayıcı kabul/ret eder.
/// Şirket yalnız kendi isteklerini, doğrulayıcı yalnız kendisine gelenleri görür.
/// </summary>
[ApiController]
[Authorize]
[Route("api/partnerships")]
public class PartnershipsController(UserManager<ApplicationUser> userManager, MrvTrDbContext db) : ControllerBase
{
    private async Task<(ApplicationUser? me, Organization? org)> CurrentAsync()
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return (null, null);
        var org = await db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == me.OrganizationId);
        return (me, org);
    }

    private static object Dto(VerifierPartnership p) => new
    {
        p.Id, p.CompanyRef, p.CompanyName, p.VerifierId, number = p.VerifierNumber, name = p.VerifierName,
        country = p.VerifierCountry, accreditation = p.Accreditation, status = p.Status.ToString(),
        p.RequestedAt, p.RespondedAt, p.NoticeDismissed,
        companyOrg = p.Company?.Name,
    };

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var (me, org) = await CurrentAsync();
        if (me is null || org is null) return Unauthorized();
        var q = db.VerifierPartnerships.AsNoTracking().Include(p => p.Company)
            .Where(p => p.Status != PartnershipStatus.Cancelled);
        q = org.Type switch
        {
            OrganizationType.Sirket => q.Where(p => p.CompanyId == org.Id),
            OrganizationType.Dogrulayici => q.Where(p => p.VerifierId == org.Id),
            _ => q.Where(_ => false),
        };
        var rows = await q.OrderBy(p => p.RequestedAt).ToListAsync();
        return Ok(rows.Select(Dto));
    }

    [HttpPost]
    public async Task<IActionResult> Create(RequestPartnershipRequest req)
    {
        var (me, org) = await CurrentAsync();
        if (me is null || org is null) return Unauthorized();
        if (org.Type != OrganizationType.Sirket || me.Role == OrgRole.SaltOkuyucu) return Forbid();
        if (string.IsNullOrWhiteSpace(req.CompanyRef) || string.IsNullOrWhiteSpace(req.VerifierNumber))
            return BadRequest(new { message = "Company and verifier are required." });
        // THETIS: ortaklık için doğrulayıcının akreditasyon durumu Accredited veya Pending olmalı
        if (req.Accreditation is not ("Accredited" or "Pending"))
            return UnprocessableEntity(new { message = "To establish a partnership, verifier accreditation status has to be Accredited or Pending." });
        var exists = await db.VerifierPartnerships.AnyAsync(p => p.CompanyId == org.Id && p.CompanyRef == req.CompanyRef
            && p.VerifierNumber == req.VerifierNumber && (p.Status == PartnershipStatus.Pending || p.Status == PartnershipStatus.Accepted));
        if (exists) return Conflict(new { message = "A partnership with this verifier already exists." });
        if (req.VerifierId is Guid vid && !await db.Organizations.AnyAsync(o => o.Id == vid && o.Type == OrganizationType.Dogrulayici))
            return BadRequest(new { message = "Unknown verifier." });

        var p = new VerifierPartnership
        {
            CompanyId = org.Id, CompanyRef = req.CompanyRef.Trim(), CompanyName = req.CompanyName.Trim(),
            VerifierId = req.VerifierId, VerifierNumber = req.VerifierNumber.Trim(), VerifierName = req.VerifierName.Trim(),
            VerifierCountry = req.VerifierCountry?.Trim() ?? "", Accreditation = req.Accreditation, RequestedByUserId = me.Id,
        };
        db.VerifierPartnerships.Add(p);
        await db.SaveChangesAsync();
        return Ok(Dto(p));
    }

    private async Task<IActionResult> RespondAsync(Guid id, PartnershipStatus to)
    {
        var (me, org) = await CurrentAsync();
        if (me is null || org is null) return Unauthorized();
        if (org.Type != OrganizationType.Dogrulayici || me.Role == OrgRole.SaltOkuyucu) return Forbid();
        var p = await db.VerifierPartnerships.Include(x => x.Company).FirstOrDefaultAsync(x => x.Id == id && x.VerifierId == org.Id);
        if (p is null) return NotFound();
        if (p.Status != PartnershipStatus.Pending) return Conflict(new { message = "Only pending requests can be answered." });
        p.Status = to;
        p.RespondedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(Dto(p));
    }

    [HttpPost("{id:guid}/accept")]
    public Task<IActionResult> Accept(Guid id) => RespondAsync(id, PartnershipStatus.Accepted);

    [HttpPost("{id:guid}/reject")]
    public Task<IActionResult> Reject(Guid id) => RespondAsync(id, PartnershipStatus.Rejected);

    private async Task<(VerifierPartnership? p, IActionResult? error)> OwnAsync(Guid id)
    {
        var (me, org) = await CurrentAsync();
        if (me is null || org is null) return (null, Unauthorized());
        if (org.Type != OrganizationType.Sirket) return (null, Forbid());
        var p = await db.VerifierPartnerships.FirstOrDefaultAsync(x => x.Id == id && x.CompanyId == org.Id);
        return p is null ? (null, NotFound()) : (p, null);
    }

    /// <summary>Şirket ortaklığı iptal eder (geçmiş korunur).</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Cancel(Guid id)
    {
        var (p, error) = await OwnAsync(id);
        if (error is not null) return error;
        p!.Status = PartnershipStatus.Cancelled;
        p.RespondedAt ??= DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(new { cancelled = true });
    }

    /// <summary>"Verifier X has accepted your partnership request" bandını kapat.</summary>
    [HttpPost("{id:guid}/dismiss")]
    public async Task<IActionResult> Dismiss(Guid id)
    {
        var (p, error) = await OwnAsync(id);
        if (error is not null) return error;
        p!.NoticeDismissed = true;
        await db.SaveChangesAsync();
        return Ok(new { dismissed = true });
    }
}
