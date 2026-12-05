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

/// <summary>
/// THETIS akreditasyon: doğrulayıcı Config › Verifiers › Edit › Accreditations'ta kaydı girer
/// (Save and notify / Save without notifying); sistem yöneticisi durumu belirler (Accredited, Pending, …).
/// </summary>
[ApiController]
[Authorize]
public class AccreditationsController(UserManager<ApplicationUser> userManager, MrvTrDbContext db,
    ILogger<AccreditationsController> log, MrvTr.Infrastructure.Email.EmailSender mail, MrvTr.Application.Messaging.MessageBoard board) : ControllerBase
{
    public record AccreditationRequest(string? Number, string? Nab, DateOnly? AccreditationDate, string? Observations, bool Active, bool Notify);
    public record StatusRequest(AccreditationStatus? Status);

    private static object Dto(VerifierAccreditation a) => new
    {
        a.Id, a.VerifierId, a.Number, a.Nab, a.AccreditationDate, a.Observations, status = a.Status?.ToString(), active = a.IsActive,
        a.CreatedAt, a.NotifiedAt, a.DeactivatedAt, a.DeactivatedBy,
        history = a.Events.OrderByDescending(e => e.At).Select(e => new { e.At, user = e.UserName, entity = e.Entity, status = e.Status?.ToString() }),
    };

    private async Task<(ApplicationUser? me, Organization? verifier, IActionResult? error)> VerifierCompanyAsync(Guid verifierId, bool edit)
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return (null, null, Unauthorized());
        var account = await db.Organizations.FindAsync(me.OrganizationId);
        if (account is null || account.Type != OrganizationType.Dogrulayici || (edit && me.Role != OrgRole.KurumYoneticisi)) return (me, null, Forbid());
        var v = await ConfigController.VerifierCompanies(db, account.Id).FirstOrDefaultAsync(o => o.Id == verifierId);
        return v is null ? (me, null, NotFound()) : (me, v, null);
    }

    [HttpGet("api/config/verifiers/{verifierId:guid}/accreditations")]
    public async Task<IActionResult> List(Guid verifierId)
    {
        var (_, v, error) = await VerifierCompanyAsync(verifierId, false);
        if (error is not null) return error;
        var list = await db.VerifierAccreditations.Include(a => a.Events).Where(a => a.VerifierId == v!.Id)
            .OrderBy(a => a.AccreditationDate).ToListAsync();
        return Ok(new { accreditations = list.Select(Dto) });
    }

    private IActionResult? Validate(AccreditationRequest req)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(req.Number)) missing.Add("Accreditation Number");
        if (string.IsNullOrWhiteSpace(req.Nab)) missing.Add("NAB");
        if (req.AccreditationDate is null) missing.Add("Date of Accreditation");
        if (missing.Count > 0) return UnprocessableEntity(new { message = $"Please fill in the mandatory fields: {string.Join(", ", missing)}." });
        if (req.Number!.Trim().Length > 100 || req.Nab!.Trim().Length > 200 || (req.Observations ?? "").Length > 2000)
            return UnprocessableEntity(new { message = "One or more fields are too long." });
        if (req.AccreditationDate > TurkeyTime.Today)
            return UnprocessableEntity(new { message = "The date of accreditation cannot be in the future." });
        return null;
    }

    // Aktif işaretlenen kayıt diğerlerini pasifler; kurumun ilk kaydı her zaman aktiftir
    private async Task SetActiveAsync(VerifierAccreditation a, bool wantActive)
    {
        // E2: pasifleştirilmiş kayıtlar sayılmaz
        var others = await db.VerifierAccreditations.Where(x => x.VerifierId == a.VerifierId && x.Id != a.Id && x.DeactivatedAt == null).ToListAsync();
        if (others.Count == 0) wantActive = true;
        if (wantActive) foreach (var o in others) o.IsActive = false;
        else if (a.IsActive && !others.Any(o => o.IsActive)) wantActive = true;   // tek aktif kaydı pasifleyemez
        a.IsActive = wantActive;
    }

    private void Notify(VerifierAccreditation a, Organization v, bool notify)
    {
        if (!notify) return;
        a.NotifiedAt = DateTime.UtcNow;
        log.LogInformation("[MRV-TR] System Administrator notification: confirm accreditation {Number} ({Nab}) of verifier {Verifier}",
            a.Number, a.Nab, v.Name);
    }

    [HttpPost("api/config/verifiers/{verifierId:guid}/accreditations")]
    public async Task<IActionResult> Add(Guid verifierId, AccreditationRequest req)
    {
        var (me, v, error) = await VerifierCompanyAsync(verifierId, true);
        if (error is not null) return error;
        if (Validate(req) is { } bad) return bad;
        var a = new VerifierAccreditation
        {
            VerifierId = v!.Id, Number = req.Number!.Trim(), Nab = req.Nab!.Trim(), AccreditationDate = req.AccreditationDate!.Value,
            Observations = string.IsNullOrWhiteSpace(req.Observations) ? null : req.Observations.Trim(),
            Events = [new AccreditationStatusEvent { UserName = me!.FullName ?? me.UserName ?? "", Entity = "Verifier" }],
        };
        db.VerifierAccreditations.Add(a);
        await SetActiveAsync(a, req.Active);
        Notify(a, v, req.Notify);
        await db.SaveChangesAsync();
        await AccreditationSync.ApplyAsync(db, v.Id);
        await db.SaveChangesAsync();
        return Ok(Dto(a));
    }

    [HttpPut("api/config/verifiers/{verifierId:guid}/accreditations/{id:guid}")]
    public async Task<IActionResult> Update(Guid verifierId, Guid id, AccreditationRequest req)
    {
        var (me, v, error) = await VerifierCompanyAsync(verifierId, true);
        if (error is not null) return error;
        var a = await db.VerifierAccreditations.Include(x => x.Events).FirstOrDefaultAsync(x => x.Id == id && x.VerifierId == v!.Id);
        if (a is null) return NotFound();
        if (a.DeactivatedAt is not null) return Conflict(new { message = "This accreditation record has been deactivated. Reactivate it before editing." });
        if (Validate(req) is { } bad) return bad;
        var number = req.Number!.Trim(); var nab = req.Nab!.Trim();
        // onaylanmış kaydın künyesi değişirse durum yeniden onaya düşer
        if (a.Status is not null && (a.Number != number || a.Nab != nab || a.AccreditationDate != req.AccreditationDate))
        {
            a.Status = null;
            db.AccreditationStatusEvents.Add(new AccreditationStatusEvent { AccreditationId = a.Id, UserName = me!.FullName ?? me.UserName ?? "", Entity = "Verifier" });
        }
        a.Number = number; a.Nab = nab; a.AccreditationDate = req.AccreditationDate!.Value;
        a.Observations = string.IsNullOrWhiteSpace(req.Observations) ? null : req.Observations.Trim();
        await SetActiveAsync(a, req.Active);
        Notify(a, v!, req.Notify);
        await db.SaveChangesAsync();
        await AccreditationSync.ApplyAsync(db, v!.Id);
        await db.SaveChangesAsync();
        await db.Entry(a).Collection(x => x.Events).LoadAsync();
        return Ok(Dto(a));
    }

    /// <summary>E2: akreditasyon kaydı silinmez, pasifleştirilir; geçmişte kalır, hiçbir hesaplamada sayılmaz.</summary>
    [HttpPost("api/config/verifiers/{verifierId:guid}/accreditations/{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid verifierId, Guid id)
    {
        var (me, v, error) = await VerifierCompanyAsync(verifierId, true);
        if (error is not null) return error;
        var a = await db.VerifierAccreditations.Include(x => x.Events).FirstOrDefaultAsync(x => x.Id == id && x.VerifierId == v!.Id);
        if (a is null) return NotFound();
        if (a.DeactivatedAt is not null) return Conflict(new { message = "This accreditation record is already deactivated." });
        a.DeactivatedAt = DateTime.UtcNow; a.DeactivatedBy = me!.FullName ?? me.UserName ?? "";
        var wasActive = a.IsActive; a.IsActive = false;
        if (wasActive)
        {
            // başka geçerli kayıt varsa en yenisi etkin olur; yoksa kurumun etkin akreditasyonu kalmaz
            var next = await db.VerifierAccreditations.Where(x => x.VerifierId == a.VerifierId && x.Id != a.Id && x.DeactivatedAt == null)
                .OrderByDescending(x => x.AccreditationDate).FirstOrDefaultAsync();
            if (next is not null) next.IsActive = true;
        }
        await db.SaveChangesAsync();
        await AccreditationSync.ApplyAsync(db, v!.Id);
        await db.SaveChangesAsync();
        return Ok(Dto(a));
    }

    [HttpPost("api/config/verifiers/{verifierId:guid}/accreditations/{id:guid}/reactivate")]
    public async Task<IActionResult> Reactivate(Guid verifierId, Guid id)
    {
        var (_, v, error) = await VerifierCompanyAsync(verifierId, true);
        if (error is not null) return error;
        var a = await db.VerifierAccreditations.Include(x => x.Events).FirstOrDefaultAsync(x => x.Id == id && x.VerifierId == v!.Id);
        if (a is null) return NotFound();
        if (a.DeactivatedAt is null) return Conflict(new { message = "This accreditation record is not deactivated." });
        a.DeactivatedAt = null; a.DeactivatedBy = null;
        var anyActive = await db.VerifierAccreditations.AnyAsync(x => x.VerifierId == a.VerifierId && x.Id != a.Id && x.IsActive && x.DeactivatedAt == null);
        a.IsActive = !anyActive;
        await db.SaveChangesAsync();
        await AccreditationSync.ApplyAsync(db, v!.Id);
        await db.SaveChangesAsync();
        return Ok(Dto(a));
    }

    private static MrvTr.Infrastructure.Email.EmailSender.L StatusText(AccreditationStatus? s) => s switch
    {
        AccreditationStatus.Accredited => new("Accredited", "Akredite"),
        AccreditationStatus.Pending => new("Pending", "Beklemede"),
        AccreditationStatus.NotConfirmed => new("Not confirmed", "Onaylanmadı"),
        AccreditationStatus.Suspended => new("Suspended", "Askıya alındı"),
        AccreditationStatus.Withdrawn => new("Withdrawn", "Geri çekildi"),
        _ => new("", ""),
    };

    // ---- Sistem yöneticisi: NAB'a danışarak durumu belirler ----
    private async Task<(ApplicationUser? me, IActionResult? error)> AdminAsync()
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return (null, Unauthorized());
        var org = await db.Organizations.FindAsync(me.OrganizationId);
        return org?.Type == OrganizationType.SistemYonetimi ? (me, null) : (me, Forbid());
    }

    [HttpGet("api/admin/accreditations")]
    public async Task<IActionResult> AdminList()
    {
        var (_, error) = await AdminAsync();
        if (error is not null) return error;
        var list = await db.VerifierAccreditations.Include(a => a.Events).Include(a => a.Verifier)
            .OrderBy(a => a.Status != null).ThenByDescending(a => a.NotifiedAt).ThenBy(a => a.Verifier.Name).ToListAsync();
        return Ok(new
        {
            accreditations = list.Select(a => new
            {
                a.Id, verifier = a.Verifier.Name, verifierNumber = a.Verifier.ImoCompanyNumber, verifierCountry = a.Verifier.Country,
                a.Number, a.Nab, a.AccreditationDate, a.Observations, status = a.Status?.ToString(), active = a.IsActive, a.NotifiedAt, a.DeactivatedAt,
                history = a.Events.OrderByDescending(e => e.At).Select(e => new { e.At, user = e.UserName, entity = e.Entity, status = e.Status?.ToString() }),
            }),
        });
    }

    [HttpPut("api/admin/accreditations/{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, StatusRequest req)
    {
        var (me, error) = await AdminAsync();
        if (error is not null) return error;
        if (req.Status is null || !Enum.IsDefined(req.Status.Value))
            return UnprocessableEntity(new { message = "Please select an accreditation status." });
        var a = await db.VerifierAccreditations.Include(x => x.Events).FirstOrDefaultAsync(x => x.Id == id);
        if (a is null) return NotFound();
        if (a.DeactivatedAt is not null) return Conflict(new { message = "This accreditation record has been deactivated by the verifier." });
        if (a.Status == req.Status) return Ok(new { status = a.Status.ToString() });
        a.Status = req.Status;
        db.AccreditationStatusEvents.Add(new AccreditationStatusEvent { AccreditationId = a.Id, UserName = me!.FullName ?? me.UserName ?? "", Entity = "System Admin", Status = req.Status });
        await db.SaveChangesAsync();
        await AccreditationSync.ApplyAsync(db, a.VerifierId);
        await db.SaveChangesAsync();
        // H48: doğrulayıcıya (kurumun ve bağlı olduğu hesabın kullanıcıları) durum değişikliği bildirilir
        var verifier = await db.Organizations.FindAsync(a.VerifierId);
        var orgIds = new[] { a.VerifierId, verifier?.ParentOrganizationId ?? a.VerifierId };
        foreach (var u in await db.Users.Where(u => orgIds.Contains(u.OrganizationId) && u.Email != null).ToListAsync())
            await mail.SendAsync(u.Email!, new("[MRV-TR] Accreditation status changed", "[MRV-TR] Akreditasyon durumu değişti"),
                MrvTr.Infrastructure.Email.EmailSender.Dear(u.FullName ?? u.UserName)
                + new MrvTr.Infrastructure.Email.EmailSender.L(
                    $"<p>The System Administrator has changed the accreditation status of {System.Net.WebUtility.HtmlEncode(verifier?.Name ?? "")} "
                    + $"(accreditation number {System.Net.WebUtility.HtmlEncode(a.Number)}) to <b>{StatusText(a.Status).En}</b>.</p>",
                    $"<p>Sistem Yöneticisi {System.Net.WebUtility.HtmlEncode(verifier?.Name ?? "")} kuruluşunun akreditasyon durumunu "
                    + $"(akreditasyon numarası {System.Net.WebUtility.HtmlEncode(a.Number)}) <b>{StatusText(a.Status).Tr}</b> olarak değiştirdi.</p>")
                + MrvTr.Infrastructure.Email.EmailSender.NoReply);
        // H19: mesaj panosu
        await board.ToOrganizationAsync(verifier?.ParentOrganizationId ?? a.VerifierId,
            a.Status is AccreditationStatus.Suspended or AccreditationStatus.Withdrawn ? MessageLevel.Error : MessageLevel.Info,
            $"The System Administrator has changed the accreditation status of {verifier?.Name} ({a.Number}) to {a.Status}.", "#private/config");
        return Ok(new { status = a.Status.ToString() });
    }
}
