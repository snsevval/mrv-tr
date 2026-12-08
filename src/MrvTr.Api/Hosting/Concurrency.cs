using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Hosting;

/// <summary>
/// Eşzamanlı düzenleme koruması (iyimser kilit) — HTTP'nin standart ETag / If-Match yöntemiyle.
///
/// Emisyon raporu ve izleme planı yanıtları kaydın o anki sürümünü taşır (ETag = PostgreSQL satır sürümü xmin; satır her
/// güncellendiğinde değişir; tablo değişiklikleri de ana kaydın UpdatedAt'ini güncellediği için sürümü değiştirir).
/// Arayüz değişiklik isteğinde "ben şu sürümü düzenliyordum" der (If-Match). Kayıt bu arada başkası tarafından değiştirildiyse
/// istek 412 ile reddedilir: Ayşe'nin değişikliği Mehmet'in kaydıyla sessizce ezilmez.
/// If-Match göndermeyen istemci (eski istemci, testler, içe aktarım) denetlenmez.
/// </summary>
public static partial class Concurrency
{
    public const string ChangedMessage = "This record was changed by someone else while you were editing it. Please reload the page and try again.";

    [GeneratedRegex(@"^/api/(emission-reports|monitoring-plans)/([0-9a-fA-F-]{36})(?:/|$)")]
    private static partial Regex VersionedPath();

    private static async Task<string?> CurrentVersionAsync(MrvTrDbContext db, string resource, Guid id) =>
        resource == "emission-reports"
            ? await db.Database.SqlQuery<string>($"""SELECT xmin::text AS "Value" FROM "EmissionReports" WHERE "Id" = {id}""").FirstOrDefaultAsync()
            : await db.Database.SqlQuery<string>($"""SELECT xmin::text AS "Value" FROM "MonitoringPlans" WHERE "Id" = {id}""").FirstOrDefaultAsync();

    private static string Tag(string version) => $"\"{version}\"";

    private static async Task<bool> VisibleAsync(HttpContext ctx, MrvTrDbContext db, string resource, Guid id)
    {
        var actor = await ctx.RequestServices.GetRequiredService<MrvTr.Api.Services.ActorResolver>().FindAsync(ctx.User);
        if (actor is null) return false;   // oturum yok: uç nokta 401 verir
        return resource == "emission-reports"
            ? await ctx.RequestServices.GetRequiredService<MrvTr.Application.Reports.ReportAccess>().Visible(db.EmissionReports, actor).AnyAsync(r => r.Id == id)
            : await ctx.RequestServices.GetRequiredService<MrvTr.Application.Plans.MonitoringPlanService>().Visible(db.MonitoringPlans, actor).AnyAsync(p => p.Id == id);
    }

    public static WebApplication UseOptimisticConcurrency(this WebApplication app)
    {
        app.Use(async (ctx, next) =>
        {
            var m = VersionedPath().Match(ctx.Request.Path.Value ?? "");
            if (!m.Success || !Guid.TryParse(m.Groups[2].Value, out var id)) { await next(); return; }
            var resource = m.Groups[1].Value;
            var db = ctx.RequestServices.GetRequiredService<MrvTrDbContext>();

            var ifMatch = ctx.Request.Headers.IfMatch.ToString();
            if (!HttpMethods.IsGet(ctx.Request.Method) && !string.IsNullOrWhiteSpace(ifMatch) && ifMatch != "*"
                // Sürüm yalnız kaydı GÖREBİLEN kullanıcı için karşılaştırılır: göremeyen biri 412'den kaydın varlığını öğrenemez
                && await VisibleAsync(ctx, db, resource, id))
            {
                var current = await CurrentVersionAsync(db, resource, id);
                // kayıt yoksa uç nokta kendi 404'ünü verir; varsa ve sürüm farklıysa değişiklik reddedilir
                if (current is not null && ifMatch.Trim() != Tag(current))
                {
                    MrvTr.Infrastructure.Telemetry.ConcurrencyConflicts.Add(1, new KeyValuePair<string, object?>("resource", resource));
                    ctx.Response.StatusCode = StatusCodes.Status412PreconditionFailed;
                    await ctx.Response.WriteAsJsonAsync(new { message = ChangedMessage, code = MrvTr.Application.Common.ErrorCodes.StaleVersion });
                    return;
                }
            }

            // başarılı yanıt kaydın (değişiklik sonrası) güncel sürümünü taşır
            ctx.Response.OnStarting(async () =>
            {
                if (ctx.Response.StatusCode is >= 200 and < 300 && await CurrentVersionAsync(db, resource, id) is { } version)
                    ctx.Response.Headers.ETag = Tag(version);
            });
            await next();
        });
        return app;
    }
}
