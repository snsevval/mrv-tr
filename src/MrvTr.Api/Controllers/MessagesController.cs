using MrvTr.Application.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Controllers;

/// <summary>
/// H19 / H67: kullanıcının mesaj panosu (Message Boards) ve uyarı geçmişi (Alert history); sistem yöneticisi duyuruları.
/// Her kullanıcı yalnız kendi mesajlarını görür ve kapatır.
/// </summary>
[ApiController]
[Authorize]
public class MessagesController(UserManager<ApplicationUser> userManager, MrvTrDbContext db, MrvTr.Application.Messaging.MessageBoard board) : ControllerBase
{
    public record DismissRequest(List<Guid>? Ids);
    public record AnnouncementRequest(string? Text, MessageLevel Level = MessageLevel.Info, string? Audience = "All");

    private static object Dto(UserMessage m) => new
    {
        m.Id, level = m.Level.ToString(), m.Text, m.Link, m.CreatedAt, m.DismissedAt, announcement = m.AnnouncementId != null,
    };

    /// <summary>Panodaki (kapatılmamış) mesajlar ve geçmiş (kapatılanlar dahil son 200).</summary>
    [HttpGet("api/messages")]
    public async Task<IActionResult> Mine()
    {
        var id = userManager.GetUserId(User);
        if (id is null) return Unauthorized();
        var active = await db.UserMessages.AsNoTracking().Where(m => m.UserId == id && m.DismissedAt == null)
            .OrderByDescending(m => m.CreatedAt).Take(200).ToListAsync();
        var history = await db.UserMessages.AsNoTracking().Where(m => m.UserId == id)
            .OrderByDescending(m => m.CreatedAt).Take(200).ToListAsync();
        return Ok(new { active = active.Select(Dto), history = history.Select(Dto) });
    }

    [HttpPost("api/messages/dismiss")]
    public async Task<IActionResult> Dismiss(DismissRequest req)
    {
        var id = userManager.GetUserId(User);
        if (id is null) return Unauthorized();
        var ids = (req.Ids ?? []).Distinct().ToList();
        if (ids.Count == 0) return UnprocessableEntity(new { message = "Select the messages to dismiss." });
        var list = await db.UserMessages.Where(m => m.UserId == id && ids.Contains(m.Id) && m.DismissedAt == null).ToListAsync();
        foreach (var m in list) m.DismissedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(new { dismissed = list.Count });
    }

    private async Task<(ApplicationUser? me, IActionResult? error)> AdminAsync()
    {
        var me = await userManager.GetUserAsync(User);
        if (me is null) return (null, Unauthorized());
        var org = await db.Organizations.FindAsync(me.OrganizationId);
        return org?.Type == OrganizationType.SistemYonetimi ? (me, null) : (me, Forbid());
    }

    [HttpGet("api/admin/announcements")]
    public async Task<IActionResult> Announcements()
    {
        var (_, error) = await AdminAsync();
        if (error is not null) return error;
        return Ok(new { announcements = await db.Announcements.AsNoTracking().OrderByDescending(a => a.CreatedAt).Take(200)
            .Select(a => new { a.Id, level = a.Level.ToString(), a.Text, a.Audience, a.CreatedAt, a.ByUserName, a.Recipients }).ToListAsync() });
    }

    /// <summary>Duyuru (ör. planlı bakım): hedef kitledeki her kullanıcının panosuna düşer.</summary>
    [HttpPost("api/admin/announcements")]
    public async Task<IActionResult> Announce(AnnouncementRequest req)
    {
        var (me, error) = await AdminAsync();
        if (error is not null) return error;
        var text = (req.Text ?? "").Trim();
        if (text.Length == 0) return UnprocessableEntity(new { message = "Please enter the announcement text." });
        if (text.Length > MrvTr.Application.Messaging.MessageBoard.MaxText) return UnprocessableEntity(new { message = "The announcement is too long (max 2000 characters)." });
        if (!Enum.IsDefined(req.Level)) return UnprocessableEntity(new { message = "Unknown message type." });
        var audience = req.Audience ?? "All";
        OrganizationType? type = audience switch
        {
            "All" => null, "Sirket" => OrganizationType.Sirket, "Dogrulayici" => OrganizationType.Dogrulayici, "YetkiliIdare" => OrganizationType.YetkiliIdare,
            _ => (OrganizationType?)(OrganizationType)(-1),
        };
        if (type is (OrganizationType)(-1)) return UnprocessableEntity(new { message = "Unknown audience." });
        var users = await db.Users.Where(u => type == null || db.Organizations.Any(o => o.Id == u.OrganizationId && o.Type == type))
            .Select(u => u.Id).ToListAsync();
        var a = new Announcement { Level = req.Level, Text = text, Audience = audience, ByUserName = me!.FullName ?? me.UserName ?? "", Recipients = users.Count };
        db.Announcements.Add(a);
        await db.SaveChangesAsync();
        await board.ToUsersAsync(users, req.Level, text, null, a.Id);
        return Ok(new { a.Id, recipients = users.Count });
    }
}
