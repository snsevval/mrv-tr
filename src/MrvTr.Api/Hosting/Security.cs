using System.Net;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Hosting;

/// <summary>
/// Sağlamlaştırma 3-5: vekil sunucu arkasında gerçek istemci adresi, istek sınırlama, güvenlik başlıkları, sağlık kontrolü.
/// </summary>
public static class Security
{
    /// <summary>Giriş denemesi: parola tahmini (kaba kuvvet) saldırısına karşı.</summary>
    public const string LoginPolicy = "login";
    /// <summary>Kayıt, parola / kullanıcı adı kurtarma, aktivasyon: e-posta bombardımanı ve hesap taramasına karşı.</summary>
    public const string SensitivePolicy = "sensitive";
    public const string TooManyRequestsMessage = "Too many attempts. Please wait a minute and try again.";

    public static IServiceCollection AddSecurity(this IServiceCollection services, IConfiguration config)
    {
        // TLS'i önde bir vekil sunucu (nginx, Render…) karşılıyorsa istemcinin gerçek adresi X-Forwarded-For'dadır.
        // ForwardLimit = 1: yalnız bizim vekil sunucumuzun eklediği son değer okunur; istemcinin kendi yazdığı sahte
        // değerler dikkate alınmaz. Bu ayar olmadan istek sınırlama herkesi tek adres sayıp hepsini birden kilitlerdi.
        if (config.GetValue<bool>("Hosting:ExternalHttps"))
            services.Configure<ForwardedHeadersOptions>(o =>
            {
                o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                o.ForwardLimit = 1;
                o.KnownIPNetworks.Clear();
                o.KnownProxies.Clear();
            });

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (ctx, token) =>
            {
                if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
                    ctx.HttpContext.Response.Headers.RetryAfter = ((int)retry.TotalSeconds).ToString();
                await ctx.HttpContext.Response.WriteAsJsonAsync(new { message = TooManyRequestsMessage, code = MrvTr.Application.Common.ErrorCodes.RateLimited }, token);
            };
            o.AddPolicy(LoginPolicy, ctx => PerClientPerMinute(ctx, LoginPolicy, defaultLimit: 20));
            o.AddPolicy(SensitivePolicy, ctx => PerClientPerMinute(ctx, SensitivePolicy, defaultLimit: 5));
        });

        services.AddHealthChecks()
            .AddDbContextCheck<MrvTrDbContext>("database", tags: ["ready"])
            .AddCheck<EmailOutboxHealthCheck>("email-outbox", tags: ["ready"])
            .AddCheck<DocumentStorageHealthCheck>("document-storage", tags: ["ready"]);
        return services;
    }

    /// <summary>
    /// İstemci adresi başına dakikalık sınır. Ayar istek anında okunur (RateLimiting:Enabled, RateLimiting:{policy}PerMinute).
    /// Kurum ağlarında çok kullanıcı tek adresten çıkar; sınırlar bu yüzden tek kişiye göre değil ofise göre seçildi.
    /// </summary>
    private static RateLimitPartition<string> PerClientPerMinute(HttpContext ctx, string policy, int defaultLimit)
    {
        var config = ctx.RequestServices.GetRequiredService<IConfiguration>();
        if (!config.GetValue("RateLimiting:Enabled", true)) return RateLimitPartition.GetNoLimiter("disabled");
        var limit = config.GetValue($"RateLimiting:{policy}PerMinute", defaultLimit);
        var client = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter($"{policy}:{client}", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
    }

    // Arayüz yalnız kendi sunucusundan kod, stil, yazı tipi ve veri yükler. Satır içi stil (style="…") eski arayüzde
    // yaygın olduğu için izinli; satır içi KOD izinli değil (XSS'in en yaygın yolu).
    private const string DefaultCsp =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; " +
        "font-src 'self' data:; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>Boru hattının başında: gerçek istemci adresi, güvenlik başlıkları, HSTS.</summary>
    public static WebApplication UseSecurity(this WebApplication app)
    {
        if (app.Configuration.GetValue<bool>("Hosting:ExternalHttps")) app.UseForwardedHeaders();
        if (!app.Environment.IsDevelopment()) app.UseHsts();   // tarayıcı bu siteye bir yıl yalnız HTTPS ile gelir

        var csp = app.Configuration["Security:ContentSecurityPolicy"] ?? DefaultCsp;
        var cspHeader = app.Configuration.GetValue<bool>("Security:CspReportOnly")
            ? "Content-Security-Policy-Report-Only" : "Content-Security-Policy";
        app.Use(async (ctx, next) =>
        {
            ctx.Response.OnStarting(() =>
            {
                var h = ctx.Response.Headers;
                h["X-Content-Type-Options"] = "nosniff";              // tarayıcı dosya türünü tahmin etmez
                h["X-Frame-Options"] = "DENY";                         // site başka bir sitenin içine gömülemez (tıklama hilesi)
                h["Referrer-Policy"] = "strict-origin-when-cross-origin";
                h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
                h["Cross-Origin-Opener-Policy"] = "same-origin";
                h[cspHeader] = csp;
                // Emisyon ve kişisel veri içeren API yanıtları tarayıcıda / ara sunucularda önbelleğe alınmaz
                if (ctx.Request.Path.StartsWithSegments("/api")) h.CacheControl = "no-store";
                return Task.CompletedTask;
            });
            await next();
        });
        return app;
    }

    /// <summary>
    /// /api/health/live: süreç ayakta mı (yeniden başlatma kararı). /api/health/ready: veritabanı dahil istek almaya hazır mı
    /// (yük dengeleyicinin trafik gönderme kararı). Mevcut /api/health olduğu gibi kalır.
    /// </summary>
    public static WebApplication MapHealth(this WebApplication app)
    {
        app.MapHealthChecks("/api/health/live", new HealthCheckOptions { Predicate = _ => false, ResponseWriter = WriteHealth });
        app.MapHealthChecks("/api/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready"), ResponseWriter = WriteHealth });
        return app;
    }

    private static Task WriteHealth(HttpContext ctx, HealthReport report)
    {
        ctx.Response.ContentType = "application/json";
        // Yalnız durum: iç ayrıntı (bağlantı dizesi, hata metni) dışarı verilmez
        return ctx.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            status = report.Status.ToString(),
            checks = report.Entries.ToDictionary(e => e.Key, e => e.Value.Status.ToString()),
        }));
    }
}
