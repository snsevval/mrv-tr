using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Messaging;

/// <summary>
/// H19 / H67: kullanıcı mesaj panosu. Sistem olayı e-postayla bildirildiği her yerde ilgili kullanıcıların panosuna da
/// mesaj düşer; e-posta ulaşmasa da kullanıcı sistem içinde haberdar olur. Kullanıcı başına ayrı satır tutulur
/// (her kullanıcı kendi mesajını kapatır, geçmişi korunur).
/// </summary>
public class MessageBoard(MrvTrDbContext db)
{
    public const int MaxText = 2000;

    public async Task ToUsersAsync(IEnumerable<string> userIds, MessageLevel level, string text, string? link = null, Guid? announcementId = null)
    {
        var ids = userIds.Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
        if (ids.Count == 0) return;
        var body = text.Length > MaxText ? text[..MaxText] : text;
        foreach (var id in ids)
            db.UserMessages.Add(new UserMessage { UserId = id, Level = level, Text = body, Link = link, AnnouncementId = announcementId });
        await db.SaveChangesAsync();
    }

    /// <summary>E-posta adresleri üzerinden (bildirimlerin alıcı listesiyle aynı kişiler).</summary>
    public async Task ToEmailsAsync(IEnumerable<string> emails, MessageLevel level, string text, string? link = null)
    {
        var list = emails.Where(e => !string.IsNullOrEmpty(e)).Distinct().ToList();
        if (list.Count == 0) return;
        var ids = await db.Users.Where(u => u.Email != null && list.Contains(u.Email)).Select(u => u.Id).ToListAsync();
        await ToUsersAsync(ids, level, text, link);
    }

    /// <summary>Kurumun (ve alt kurumlarının, ör. doğrulayıcı hesabının kuruluşları) bütün kullanıcıları.</summary>
    public async Task ToOrganizationAsync(Guid organizationId, MessageLevel level, string text, string? link = null)
    {
        var ids = await db.Users.Where(u => u.OrganizationId == organizationId
                || db.Organizations.Any(o => o.Id == u.OrganizationId && o.ParentOrganizationId == organizationId))
            .Select(u => u.Id).ToListAsync();
        await ToUsersAsync(ids, level, text, link);
    }
}
