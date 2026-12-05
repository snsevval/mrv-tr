using MrvTr.Application.Common;
using MrvTr.Application.Messaging;
using MrvTr.Infrastructure.Email;
using MrvTr.Application.Messaging;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Administration;

/// <summary>
/// H19 / H67: kullanıcının mesaj panosu (Message Boards) ve uyarı geçmişi (Alert history); sistem yöneticisi duyuruları.
/// Her kullanıcı yalnız kendi mesajlarını görür ve kapatır.
/// </summary>
public sealed class MessageService(UserManager<ApplicationUser> userManager, MrvTrDbContext db, MrvTr.Application.Messaging.MessageBoard board)
{
    private static Result<object> Ok(object value) => Result<object>.Success(value);
    private static Result<object> Ok() => Result<object>.Success(Nothing.Value);
    private static Result<object> CreatedAt(string location, object body) => Result<object>.Success(new Common.CreatedAt(location, body));

    public record DismissRequest(List<Guid>? Ids);
    public record AnnouncementRequest(string? Text, MessageLevel Level = MessageLevel.Info, string? Audience = "All");

    private static MessageView Dto(UserMessage m) =>
        new(m.Id, m.Level, m.Text, m.Link, m.CreatedAt, m.DismissedAt, m.AnnouncementId != null);

    /// <summary>Panodaki (kapatılmamış) mesajlar ve geçmiş (kapatılanlar dahil son 200).</summary>
    public async Task<Result<MessageBoardView>> Mine(Actor actor)
    {
        var id = actor.UserId;
        if (id is null) return Error.Forbidden();
        var active = await db.UserMessages.AsNoTracking().Where(m => m.UserId == id && m.DismissedAt == null)
            .OrderByDescending(m => m.CreatedAt).Take(200).ToListAsync();
        var history = await db.UserMessages.AsNoTracking().Where(m => m.UserId == id)
            .OrderByDescending(m => m.CreatedAt).Take(200).ToListAsync();
        return new MessageBoardView([.. active.Select(Dto)], [.. history.Select(Dto)]);
    }
    public async Task<Result<object>> Dismiss(Actor actor, DismissRequest req)
    {
        var id = actor.UserId;
        if (id is null) return Error.Forbidden();
        var ids = (req.Ids ?? []).Distinct().ToList();
        if (ids.Count == 0) return Error.Invalid("Select the messages to dismiss.");
        var list = await db.UserMessages.Where(m => m.UserId == id && ids.Contains(m.Id) && m.DismissedAt == null).ToListAsync();
        foreach (var m in list) m.DismissedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(new { dismissed = list.Count });
    }

    private async Task<(ApplicationUser? me, Error? error)> AdminAsync(Actor actor)
    {
        var me = actor.User;
        if (me is null) return (null, Error.Forbidden());
        var org = await db.Organizations.FindAsync(me.OrganizationId);
        return org?.Type == OrganizationType.SistemYonetimi ? (me, null) : (me, Error.Forbidden());
    }
    public async Task<Result<object>> Announcements(Actor actor)
    {
        var (_, error) = await AdminAsync(actor);
        if (error is not null) return error;
        return Ok(new { announcements = await db.Announcements.AsNoTracking().OrderByDescending(a => a.CreatedAt).Take(200)
            .Select(a => new { a.Id, level = a.Level.ToString(), a.Text, a.Audience, a.CreatedAt, a.ByUserName, a.Recipients }).ToListAsync() });
    }

    /// <summary>Duyuru (ör. planlı bakım): hedef kitledeki her kullanıcının panosuna düşer.</summary>
    public async Task<Result<object>> Announce(Actor actor, AnnouncementRequest req)
    {
        var (me, error) = await AdminAsync(actor);
        if (error is not null) return error;
        var text = (req.Text ?? "").Trim();
        if (text.Length == 0) return Error.Invalid("Please enter the announcement text.");
        if (text.Length > MrvTr.Application.Messaging.MessageBoard.MaxText) return Error.Invalid("The announcement is too long (max 2000 characters).");
        if (!Enum.IsDefined(req.Level)) return Error.Invalid("Unknown message type.");
        var audience = req.Audience ?? "All";
        OrganizationType? type = audience switch
        {
            "All" => null, "Sirket" => OrganizationType.Sirket, "Dogrulayici" => OrganizationType.Dogrulayici, "YetkiliIdare" => OrganizationType.YetkiliIdare,
            _ => (OrganizationType?)(OrganizationType)(-1),
        };
        if (type is (OrganizationType)(-1)) return Error.Invalid("Unknown audience.");
        var users = await db.Users.Where(u => type == null || db.Organizations.Any(o => o.Id == u.OrganizationId && o.Type == type))
            .Select(u => u.Id).ToListAsync();
        var a = new Announcement { Level = req.Level, Text = text, Audience = audience, ByUserName = me!.FullName ?? me.UserName ?? "", Recipients = users.Count };
        db.Announcements.Add(a);
        await db.SaveChangesAsync();
        await board.ToUsersAsync(users, req.Level, text, null, a.Id);
        return Ok(new { a.Id, recipients = users.Count });
    }
}

/// <summary>Mesaj panosu: kapatılmamış mesajlar ve geçmiş (kapatılanlar dahil son 200). <c>Link</c>: arayüz içi adres (#…).</summary>
public sealed record MessageBoardView(IReadOnlyList<MessageView> Active, IReadOnlyList<MessageView> History);

/// <summary><c>Announcement</c>: sistem yöneticisinin herkese duyurusu mu (kişiye özel bildirim değil).</summary>
public sealed record MessageView(Guid Id, MessageLevel Level, string Text, string? Link, DateTime CreatedAt, DateTime? DismissedAt, bool Announcement);
