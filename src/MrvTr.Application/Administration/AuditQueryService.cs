using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Common;
using MrvTr.Domain;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Administration;

public sealed record AuditQuery(string? EntityType, string? EntityId, string? UserId, string? RequestId, DateTime? From, DateTime? To);

public sealed record AuditView(DateTime At, string? UserId, string? UserName, string? RequestId, string EntityType, string EntityId,
    string Action, JsonElement Changes);

public sealed record AuditList(int Count, IReadOnlyList<AuditView> Entries);

/// <summary>Denetim izini yalnız sistem yöneticisi sorgular ("bu seferin yakıtını kim, ne zaman değiştirdi?"). En yeni 500 kayıt.</summary>
public sealed class AuditQueryService(MrvTrDbContext db)
{
    public async Task<Result<AuditList>> QueryAsync(Actor actor, AuditQuery q)
    {
        if (actor.OrganizationType != OrganizationType.SistemYonetimi) return Error.Forbidden();
        var query = db.AuditEntries.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q.EntityType)) query = query.Where(a => a.EntityType == q.EntityType);
        if (!string.IsNullOrWhiteSpace(q.EntityId)) query = query.Where(a => a.EntityId == q.EntityId);
        if (!string.IsNullOrWhiteSpace(q.UserId)) query = query.Where(a => a.UserId == q.UserId);
        if (!string.IsNullOrWhiteSpace(q.RequestId)) query = query.Where(a => a.RequestId == q.RequestId);
        if (q.From is { } from) query = query.Where(a => a.At >= from);
        if (q.To is { } to) query = query.Where(a => a.At <= to);
        var rows = await query.OrderByDescending(a => a.At).Take(500).ToListAsync();
        var ids = rows.Select(r => r.UserId).Where(x => x != null).Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.UserName);
        var list = rows.Select(r => new AuditView(r.At, r.UserId, r.UserId is null ? null : names.GetValueOrDefault(r.UserId), r.RequestId,
            r.EntityType, r.EntityId, r.Action, JsonDocument.Parse(r.Changes).RootElement)).ToList();
        return new AuditList(list.Count, list);
    }
}
