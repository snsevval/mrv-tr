using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace MrvTr.Infrastructure.Persistence;

/// <summary>Genel denetim izi: kim, ne zaman, hangi istekle, hangi kaydın hangi alanını neyden neye değiştirdi.</summary>
public class AuditEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime At { get; set; } = DateTime.UtcNow;
    /// <summary>Değişikliği yapan kullanıcı; null = sistem (zamanlanmış iş, kurulum).</summary>
    public string? UserId { get; set; }
    /// <summary>İsteğin takip numarası (X-Request-Id): aynı istekteki bütün değişiklikler ve loglar bu numarayla bulunur.</summary>
    public string? RequestId { get; set; }
    public string EntityType { get; set; } = "";
    public string EntityId { get; set; } = "";
    /// <summary>Added / Modified / Deleted</summary>
    public string Action { get; set; } = "";
    /// <summary>JSON: { alan: { old, new } } — hassas alanlar maskeli, büyük içerik boyut + SHA-256 olarak.</summary>
    public string Changes { get; set; } = "{}";
}

/// <summary>İsteği kim yapıyor (Api katmanı her istekte doldurur; arka plan işlerinde boş = sistem).</summary>
public sealed class AuditContext
{
    public string? UserId { get; set; }
    public string? RequestId { get; set; }
}

/// <summary>Değişiklik izleyicisindeki kayıtlardan denetim satırları üretir (MrvTrDbContext.SaveChanges çağırır).</summary>
internal static class AuditTrail
{
    /// <summary>Denetlenmeyen tablolar: denetim izinin kendisi, şifreleme anahtarları, e-posta kuyruğu, zamanlanmış bildirim kayıtları, mesaj panosu.</summary>
    private static readonly HashSet<string> Skipped =
        [nameof(AuditEntry), "DataProtectionKey", "OutgoingEmail", nameof(ScheduledNotice), "UserMessage", "IdentityUserToken`1"];

    /// <summary>Asla yazılmayan alanlar (yalnız "değişti" bilgisi kalır).</summary>
    private static readonly HashSet<string> Masked = new(StringComparer.OrdinalIgnoreCase)
        { "PasswordHash", "SecurityStamp", "ConcurrencyStamp", "TokenHash" };

    private const int MaxInline = 2000;

    public static List<AuditEntry> Collect(ChangeTracker tracker, AuditContext? context)
    {
        var result = new List<AuditEntry>();
        foreach (var e in tracker.Entries())
        {
            if (e.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            var type = e.Metadata.ClrType.Name;
            if (Skipped.Contains(type)) continue;
            var changes = new Dictionary<string, object?>();
            foreach (var p in e.Properties)
            {
                if (p.Metadata.IsShadowProperty() && p.Metadata.Name == "xmin") continue;
                var modified = e.State == EntityState.Modified;
                if (modified && !p.IsModified) continue;
                // Değişti mi? GERÇEK değerlerle karşılaştırılır (maskeli alanlar maskeden sonra hep "***" görünür;
                // maskeli karşılaştırma parola değişikliğini "değişiklik yok" sayıp izden düşürürdü)
                if (modified && Same(p.OriginalValue, p.CurrentValue)) continue;
                object? oldValue = e.State == EntityState.Added ? null : Describe(p.Metadata.Name, p.OriginalValue);
                object? newValue = e.State == EntityState.Deleted ? null : Describe(p.Metadata.Name, p.CurrentValue);
                changes[p.Metadata.Name] = new { old = oldValue, @new = newValue };
            }
            if (e.State == EntityState.Modified && changes.Count == 0) continue;
            var key = e.Metadata.FindPrimaryKey()?.Properties.Select(k => e.Property(k.Name))
                .Select(k => k.IsTemporary ? "(new)" : Convert.ToString(k.CurrentValue, System.Globalization.CultureInfo.InvariantCulture)) ?? [];
            result.Add(new AuditEntry
            {
                UserId = context?.UserId, RequestId = context?.RequestId, EntityType = type, EntityId = string.Join("|", key),
                Action = e.State.ToString(), Changes = JsonSerializer.Serialize(changes),
            });
        }
        return result;
    }

    private static bool Same(object? a, object? b) =>
        a is byte[] x && b is byte[] y ? x.AsSpan().SequenceEqual(y) : Equals(a, b);

    private static object? Describe(string name, object? value)
    {
        if (value is null) return null;
        if (Masked.Contains(name) || name.Contains("Password", StringComparison.OrdinalIgnoreCase)) return "***";
        return value switch
        {
            byte[] bytes => new { length = bytes.Length, sha256 = Convert.ToHexString(SHA256.HashData(bytes)) },
            string s when s.Length > MaxInline => new { length = s.Length, sha256 = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(s))) },
            _ => value,
        };
    }
}
