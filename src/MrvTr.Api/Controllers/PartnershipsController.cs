using MrvTr.Application.Messaging;
using MrvTr.Infrastructure.Email;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Controllers;

public record RequestPartnershipRequest(
    string CompanyRef, string? CompanyNumber, string CompanyName, string? CompanyCountry,
    string VerifierNumber, string VerifierName, string? VerifierCountry, string Accreditation,
    string? AccreditationNumber, string? Nab, Guid? VerifierId,
    string? CompanyNature = null, string? CompanyAddress = null, string? CompanyPpb = null);

public record ObservationRequest(string? Observation);

/// <summary>
/// Verifiers partnerships (THETIS): şirket ortaklık ister (Pending) → doğrulayıcı kabul (Established) / ret eder;
/// şirket bekleyeni geri çekebilir, kurulmuşu sonlandırabilir. Her adım "Partnership history"ye yazılır.
/// Şirket yalnız kendi isteklerini, doğrulayıcı yalnız kendisine gelenleri görür.
/// </summary>
[ApiController]
[Authorize]
[Route("api/partnerships")]
public class PartnershipsController(UserManager<ApplicationUser> userManager, MrvTrDbContext db,
    MrvTr.Infrastructure.Email.EmailSender mail, MrvTr.Application.Messaging.MessageBoard board) : ControllerBase
{
    // THETIS e-posta bildirimleri: kullanıcı Config › Edit User › Email Notifications'ta ilgili mesajı seçtiyse gönderilir.
    // Sıra numaraları arayüzdeki listelerle aynı (şirket: 1 accepts, 2 re-establishes, 3 rejects, 4 revokes · doğrulayıcı: 3 requests)
    private const int CompanyAccepts = 1, CompanyReestablishes = 2, CompanyRejects = 3, CompanyRevokes = 4, VerifierDeleted = 1, VerifierRequests = 3;

    private async Task NotifyAsync(Guid orgId, int message, MrvTr.Infrastructure.Email.EmailSender.L text, MessageLevel level = MessageLevel.Info)
    {
        var users = await db.Users.Where(u => u.OrganizationId == orgId && u.Email != null).Select(u => new { u.Id, u.Email }).ToListAsync();
        var ids = users.Select(u => u.Id).ToList();
        var subscribed = (await db.UserClaims.Where(c => ids.Contains(c.UserId) && c.ClaimType == ConfigController.NotificationsClaim)
                .Select(c => new { c.UserId, c.ClaimValue }).ToListAsync())
            .Where(c => (c.ClaimValue ?? "").Split(',').Contains(message.ToString())).Select(c => c.UserId).ToHashSet();
        var body = new MrvTr.Infrastructure.Email.EmailSender.L($"<p>{System.Net.WebUtility.HtmlEncode(text.En)}</p>", $"<p>{System.Net.WebUtility.HtmlEncode(text.Tr)}</p>")
            + MrvTr.Infrastructure.Email.EmailSender.AutoFooter;
        foreach (var u in users.Where(u => subscribed.Contains(u.Id)))
            await mail.SendAsync(u.Email!, "[MRV-TR] " + text, body);
        // H19: e-posta aboneliğinden bağımsız olarak kurumun bütün kullanıcılarının panosuna düşer (pano metni arayüzde çevrilir)
        await board.ToOrganizationAsync(orgId, level, text.En.EndsWith('.') ? text.En : text.En + ".", "#private/config");
    }

    private async Task<(ApplicationUser? me, Organization? org)> CurrentAsync()
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return (null, null);
        var org = await db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == me.OrganizationId);
        return (me, org);
    }

    private static object Dto(VerifierPartnership p, bool withHistory = false, string? currentAccreditation = null) => new
    {
        p.Id, p.CompanyRef, p.CompanyNumber, p.CompanyName, p.CompanyCountry, p.VerifierId,
        p.CompanyNature, p.CompanyAddress, p.CompanyPpb,
        registeredBy = withHistory ? p.Events.Where(e => e.Action == "Request").OrderBy(e => e.At).Select(e => e.UserName).FirstOrDefault() : null,
        // B19: kayıtlı doğrulayıcının adı ve ülkesi güncel kurum kaydından (istek anındaki kopya değil)
        number = p.VerifierNumber, name = p.Verifier?.Name ?? p.VerifierName, country = p.Verifier?.Country ?? p.VerifierCountry,
        // B19: kayıtlı doğrulayıcıda akreditasyon güncel durumdan (istek anındaki kopya değil)
        accreditation = currentAccreditation ?? p.Accreditation, p.AccreditationNumber, p.Nab, status = p.Status.ToString(),
        p.Observation, p.RequestedAt, p.RespondedAt, p.NoticeDismissed, companyOrg = p.Company?.Name,
        history = withHistory
            ? p.Events.OrderByDescending(e => e.At).Select(e => new
            {
                e.At, user = e.UserName, entity = e.Entity, action = e.Action, status = e.Status.ToString(), e.Observation,
            })
            : null,
    };

    // Olay açıkça Added olarak eklenir (izlenen bir ortaklığın koleksiyonuna, anahtarı dolu yeni nesne eklemek EF'te Update sanılır)
    private void Log(VerifierPartnership p, ApplicationUser me, string entity, string action, string observation = "") =>
        db.VerifierPartnershipEvents.Add(new VerifierPartnershipEvent
        {
            PartnershipId = p.Id, UserId = me.Id, UserName = string.IsNullOrWhiteSpace(me.FullName) ? me.UserName ?? "" : me.FullName,
            Entity = entity, Action = action, Status = p.Status, Observation = observation,
        });

    private IQueryable<VerifierPartnership> Visible(Organization org)
    {
        var q = db.VerifierPartnerships.Include(p => p.Company).Include(p => p.Verifier).AsQueryable();
        return org.Type switch
        {
            OrganizationType.Sirket => q.Where(p => p.CompanyId == org.Id),
            OrganizationType.Dogrulayici => q.Where(p => p.VerifierId == org.Id || p.Verifier!.ParentOrganizationId == org.Id),
            _ => q.Where(_ => false),
        };
    }

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var (me, org) = await CurrentAsync();
        if (me is null || org is null) return Unauthorized();
        var rows = await Visible(org).AsNoTracking().Where(p => p.Status != PartnershipStatus.Cancelled)
            .OrderBy(p => p.RequestedAt).ToListAsync();
        var current = new Dictionary<Guid, string?>();
        foreach (var vid in rows.Where(p => p.VerifierId is not null).Select(p => p.VerifierId!.Value).Distinct())
            current[vid] = (await AccreditationSync.EffectiveStatusAsync(db, vid))?.ToString();
        return Ok(rows.Select(p => Dto(p, false, p.VerifierId is Guid v && current.TryGetValue(v, out var a) ? a : null)));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id)
    {
        var (me, org) = await CurrentAsync();
        if (me is null || org is null) return Unauthorized();
        var p = await Visible(org).AsNoTracking().Include(x => x.Events).FirstOrDefaultAsync(x => x.Id == id);
        if (p is null) return NotFound();
        var acc = p.VerifierId is Guid vid ? (await AccreditationSync.EffectiveStatusAsync(db, vid))?.ToString() : null;
        return Ok(Dto(p, withHistory: true, currentAccreditation: acc));
    }

    // THETIS: "created user"lar ortaklık kuramaz (yalnız kendi kaydolmuş kullanıcı)
    private Task<bool> IsCreatedUserAsync(ApplicationUser me) =>
        db.UserClaims.AnyAsync(c => c.UserId == me.Id && c.ClaimType == ConfigController.ClaimPrefix + "createdBy");
    private ObjectResult CreatedUserForbidden() =>
        StatusCode(403, new { message = "Only self-registered users can manage partnerships." });

    [HttpPost]
    public async Task<IActionResult> Create(RequestPartnershipRequest req)
    {
        var (me, org) = await CurrentAsync();
        if (me is null || org is null) return Unauthorized();
        if (org.Type != OrganizationType.Sirket || me.Role == OrgRole.SaltOkuyucu) return Forbid();
        if (await IsCreatedUserAsync(me)) return CreatedUserForbidden();
        if (string.IsNullOrWhiteSpace(req.CompanyRef) || string.IsNullOrWhiteSpace(req.VerifierNumber))
            return BadRequest(new { message = "Company and verifier are required." });
        // B15: istek yalnız sistemde kayıtlı doğrulayıcıya gider (kabul eden bir doğrulayıcı kullanıcısı olmalı; aksi halde sonsuza kadar Pending)
        if (req.VerifierId is not Guid)
            return UnprocessableEntity(new { message = "This verifier is not registered in MRV-TR. Please ask the verifier to register before requesting a partnership." });
        // THETIS: ortaklık için doğrulayıcının akreditasyon durumu Accredited veya Pending olmalı
        // (sistemde kayıtlı doğrulayıcıda durum veritabanından okunur)
        var accreditation = req.VerifierId is Guid known
            ? (await AccreditationSync.EffectiveStatusAsync(db, known))?.ToString() ?? (await db.VerifierAuthorizations.AnyAsync(va =>
                va.VerifierId == known && va.Status == VerifierAuthorizationStatus.Yetkili && va.EndDate == null) ? "Accredited" : null)
            : req.Accreditation;
        if (accreditation is not ("Accredited" or "Pending"))
            return UnprocessableEntity(new { message = "To establish a partnership, verifier accreditation status has to be Accredited or Pending." });
        var exists = await db.VerifierPartnerships.AnyAsync(p => p.CompanyId == org.Id && p.CompanyRef == req.CompanyRef
            && p.VerifierNumber == req.VerifierNumber && (p.Status == PartnershipStatus.Pending || p.Status == PartnershipStatus.Established));
        if (exists) return Conflict(new { message = "A partnership with this verifier already exists." });
        if (req.VerifierId is Guid vid && !await db.Organizations.AnyAsync(o => o.Id == vid && o.Type == OrganizationType.Dogrulayici))
            return BadRequest(new { message = "Unknown verifier." });

        var p = new VerifierPartnership
        {
            CompanyId = org.Id, CompanyRef = req.CompanyRef.Trim(), CompanyNumber = req.CompanyNumber?.Trim() ?? "",
            CompanyName = req.CompanyName.Trim(), CompanyCountry = req.CompanyCountry?.Trim() ?? "",
            VerifierId = req.VerifierId, VerifierNumber = req.VerifierNumber.Trim(), VerifierName = req.VerifierName.Trim(),
            VerifierCountry = req.VerifierCountry?.Trim() ?? "", Accreditation = req.Accreditation,
            AccreditationNumber = req.AccreditationNumber?.Trim() ?? "", Nab = req.Nab?.Trim() ?? "", RequestedByUserId = me.Id,
            CompanyNature = Clip(req.CompanyNature, 100), CompanyAddress = Clip(req.CompanyAddress, 500), CompanyPpb = Clip(req.CompanyPpb, 200),
        };
        Log(p, me, "Company", "Request");
        db.VerifierPartnerships.Add(p);
        await db.SaveChangesAsync();
        // doğrulayıcı hesabına (doğrulayıcı kurumu alt kayıtsa üst hesabın kullanıcılarına) istek e-postası
        if (req.VerifierId is Guid target)
        {
            var account = await db.Organizations.Where(o => o.Id == target).Select(o => o.ParentOrganizationId ?? o.Id).FirstAsync();
            await NotifyAsync(account, VerifierRequests, new($"Company {p.CompanyName} has requested a partnership agreement to {p.VerifierName}",
                $"{p.CompanyName} şirketi {p.VerifierName} ile ortaklık talebinde bulundu"));
        }
        return Ok(Dto(p));
    }

    /// <summary>
    /// E1: kurulu ortaklık sona erince (doğrulayıcı iptali ya da şirketin silmesi) o doğrulayıcının şirketin gemilerindeki
    /// açık atamaları bugünle kapanır; gemiler doğrulayıcının My Fleet'inden düşer (geçmiş dönem kayıtları korunur).
    /// Aynı doğrulayıcıyla başka kurulu ortaklık varsa atamalar sürer.
    /// </summary>
    private async Task CloseAssignmentsAsync(VerifierPartnership p)
    {
        if (p.VerifierId is not Guid vid) return;
        if (await db.VerifierPartnerships.AnyAsync(x => x.Id != p.Id && x.CompanyId == p.CompanyId && x.VerifierId == vid
                && x.Status == PartnershipStatus.Established)) return;
        var today = TurkeyTime.Today;
        var ships = db.ResponsibilityPeriods.Where(rp => rp.CompanyId == p.CompanyId && rp.StartDate <= today
            && (rp.EndDate == null || rp.EndDate > today)).Select(rp => rp.ShipId);
        var open = await db.VerifierAssignments.Where(a => a.VerifierId == vid && ships.Contains(a.ShipId)
            && (a.EndDate == null || a.EndDate > today)).ToListAsync();
        foreach (var a in open) a.EndDate = a.StartDate > today ? a.StartDate : today;
    }

    private static string Clip(string? v, int max) { var t = (v ?? "").Trim(); return t.Length > max ? t[..max] : t; }

    /// <summary>
    /// Doğrulayıcı "Partnership" menüsü: Accept / Reject (Pending), Revoke (Established), Re-establish (Revoked).
    /// İsteğe bağlı gözlem geçmişe yazılır.
    /// </summary>
    private async Task<IActionResult> VerifierActionAsync(Guid id, PartnershipStatus from, PartnershipStatus to, string action, string? observation)
    {
        var (me, org) = await CurrentAsync();
        if (me is null || org is null) return Unauthorized();
        if (org.Type != OrganizationType.Dogrulayici || me.Role == OrgRole.SaltOkuyucu) return Forbid();
        if (await IsCreatedUserAsync(me)) return CreatedUserForbidden();
        var p = await db.VerifierPartnerships.Include(x => x.Company).FirstOrDefaultAsync(x => x.Id == id && (x.VerifierId == org.Id || x.Verifier!.ParentOrganizationId == org.Id));
        if (p is null) return NotFound();
        if (p.Status != from) return Conflict(new { message = $"This action is not available for a partnership in status {p.Status}." });
        var obs = (observation ?? "").Trim();
        if (obs.Length > 1000) return BadRequest(new { message = "Observation is too long (max 1000 characters)." });
        p.Status = to;
        p.RespondedAt = DateTime.UtcNow;
        Log(p, me, "Verifier", action, obs);
        if (to == PartnershipStatus.Revoked) await CloseAssignmentsAsync(p);
        await db.SaveChangesAsync();
        await (to == PartnershipStatus.Revoked
            ? NotifyAsync(p.CompanyId, CompanyRevokes, new($"Verifier {p.VerifierName} has revoked the partnership with {p.CompanyName}",
                $"Doğrulayıcı {p.VerifierName}, {p.CompanyName} ile ortaklığı iptal etti"), MessageLevel.Warning)
            : NotifyAsync(p.CompanyId, CompanyReestablishes, new($"Verifier {p.VerifierName} has re-established the partnership with {p.CompanyName}",
                $"Doğrulayıcı {p.VerifierName}, {p.CompanyName} ile ortaklığı yeniden kurdu")));
        return Ok(Dto(p));
    }

    [HttpPost("{id:guid}/revoke")]
    public Task<IActionResult> Revoke(Guid id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ObservationRequest? req) =>
        VerifierActionAsync(id, PartnershipStatus.Established, PartnershipStatus.Revoked, "Revoke", req?.Observation);

    [HttpPost("{id:guid}/reestablish")]
    public Task<IActionResult> Reestablish(Guid id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ObservationRequest? req) =>
        VerifierActionAsync(id, PartnershipStatus.Revoked, PartnershipStatus.Established, "Re-establish", req?.Observation);

    private async Task<IActionResult> RespondAsync(Guid id, bool accept, string? observation = null)
    {
        var (me, org) = await CurrentAsync();
        if (me is null || org is null) return Unauthorized();
        if (org.Type != OrganizationType.Dogrulayici || me.Role == OrgRole.SaltOkuyucu) return Forbid();
        if (await IsCreatedUserAsync(me)) return CreatedUserForbidden();
        var p = await db.VerifierPartnerships.Include(x => x.Company).FirstOrDefaultAsync(x => x.Id == id && (x.VerifierId == org.Id || x.Verifier!.ParentOrganizationId == org.Id));
        if (p is null) return NotFound();
        if (p.Status != PartnershipStatus.Pending) return Conflict(new { message = "Only pending requests can be answered." });
        p.Status = accept ? PartnershipStatus.Established : PartnershipStatus.Rejected;
        p.RespondedAt = DateTime.UtcNow;
        var obs = (observation ?? "").Trim();
        if (obs.Length > 1000) return BadRequest(new { message = "Observation is too long (max 1000 characters)." });
        Log(p, me, "Verifier", accept ? "Accept" : "Reject", obs);
        await db.SaveChangesAsync();
        // THETIS: "[THETIS-MRV] Verifier X has accepted your partnership request"
        await (accept
            ? NotifyAsync(p.CompanyId, CompanyAccepts, new($"Verifier {p.VerifierName} has accepted your partnership request",
                $"Doğrulayıcı {p.VerifierName} ortaklık talebinizi kabul etti"))
            : NotifyAsync(p.CompanyId, CompanyRejects, new($"Verifier {p.VerifierName} has rejected your partnership request",
                $"Doğrulayıcı {p.VerifierName} ortaklık talebinizi reddetti"), MessageLevel.Warning));
        return Ok(Dto(p));
    }

    [HttpPost("{id:guid}/accept")]
    public Task<IActionResult> Accept(Guid id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ObservationRequest? req) =>
        RespondAsync(id, accept: true, req?.Observation);

    [HttpPost("{id:guid}/reject")]
    public Task<IActionResult> Reject(Guid id, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ObservationRequest? req) =>
        RespondAsync(id, accept: false, req?.Observation);

    /// <summary>Şirket: bekleyen isteği geri çeker (Cancelled) ya da kurulmuş ortaklığı sonlandırır (Terminated).</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Cancel(Guid id)
    {
        var (me, org) = await CurrentAsync();
        if (me is null || org is null) return Unauthorized();
        if (org.Type != OrganizationType.Sirket || me.Role == OrgRole.SaltOkuyucu) return Forbid();
        if (await IsCreatedUserAsync(me)) return CreatedUserForbidden();
        var p = await db.VerifierPartnerships.FirstOrDefaultAsync(x => x.Id == id && x.CompanyId == org.Id);
        if (p is null) return NotFound();
        if (p.Status is not (PartnershipStatus.Pending or PartnershipStatus.Established))
            return Conflict(new { message = "This partnership is no longer active." });
        var pending = p.Status == PartnershipStatus.Pending;
        p.Status = pending ? PartnershipStatus.Cancelled : PartnershipStatus.Terminated;
        Log(p, me, "Company", pending ? "Cancel" : "Terminate");
        if (!pending) await CloseAssignmentsAsync(p);
        await db.SaveChangesAsync();
        // H68: ortaklığı silen şirket doğrulayıcıya bildirilir (doğrulayıcı bildirimi 2: "Logged company has deleted partnership with verifier")
        if (p.VerifierId is Guid vid)
        {
            var account = await db.Organizations.Where(o => o.Id == vid).Select(o => o.ParentOrganizationId ?? o.Id).FirstOrDefaultAsync();
            if (account != Guid.Empty)
                await NotifyAsync(account, VerifierDeleted, new($"Company {p.CompanyName} has deleted the partnership with {p.VerifierName}",
                    $"{p.CompanyName} şirketi {p.VerifierName} ile ortaklığı sonlandırdı"), MessageLevel.Warning);
        }
        return Ok(new { status = p.Status.ToString() });
    }

    /// <summary>Ortaklık gözlemi (Observation) — iki taraf da yazabilir, geçmişe işlenir.</summary>
    [HttpPut("{id:guid}/observation")]
    public async Task<IActionResult> SetObservation(Guid id, ObservationRequest req)
    {
        var (me, org) = await CurrentAsync();
        if (me is null || org is null) return Unauthorized();
        if (me.Role == OrgRole.SaltOkuyucu) return Forbid();
        var p = await Visible(org).FirstOrDefaultAsync(x => x.Id == id);
        if (p is null) return NotFound();
        var text = (req.Observation ?? "").Trim();
        if (text.Length > 1000) return BadRequest(new { message = "Observation is too long (max 1000 characters)." });
        p.Observation = text;
        Log(p, me, org.Type == OrganizationType.Dogrulayici ? "Verifier" : "Company", "Observation", text);
        await db.SaveChangesAsync();
        return Ok(new { saved = true });
    }

    /// <summary>"Verifier X has accepted your partnership request" bandını kapat (Dismiss message).</summary>
    [HttpPost("{id:guid}/dismiss")]
    public async Task<IActionResult> Dismiss(Guid id)
    {
        var (me, org) = await CurrentAsync();
        if (me is null || org is null) return Unauthorized();
        var p = await db.VerifierPartnerships.FirstOrDefaultAsync(x => x.Id == id && x.CompanyId == org.Id);
        if (p is null) return NotFound();
        p.NoticeDismissed = true;
        await db.SaveChangesAsync();
        return Ok(new { dismissed = true });
    }
}
