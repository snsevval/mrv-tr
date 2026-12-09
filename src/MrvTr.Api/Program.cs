using MrvTr.Application.Messaging;
using MrvTr.Infrastructure.Email;
using Microsoft.AspNetCore.DataProtection;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using MrvTr.Api.Hosting;
using MrvTr.Application;
using MrvTr.Infrastructure;
using MrvTr.Infrastructure.Persistence;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Yapılandırılmış loglama (iş verisinden ayrı — rapor NG-012)
// Her log satırı isteğin takip numarasını taşır (Hosting/ErrorHandling.cs)
builder.Host.UseSerilog((context, cfg) => cfg
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {RequestId} {Message:lj}{NewLine}{Exception}"));

builder.Services.AddErrorHandling();
builder.Services.AddSecurity(builder.Configuration);
builder.Services.AddObservability(builder.Configuration);
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddApiDocumentation();   // API sözleşmesi: Hosting/ApiDocumentation.cs

// Altyapı: EF Core (PostgreSQL) + Identity
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<MrvTr.Infrastructure.Email.EmailSender>();
builder.Services.AddScoped<MrvTr.Application.Messaging.MessageBoard>();

// Servis katmanı (iş kuralları) + onun Api'deki port uygulamaları
builder.Services.AddApplication();
builder.Services.AddScoped<MrvTr.Api.Services.ActorResolver>();
builder.Services.AddScoped<MrvTr.Application.Reports.IReportNotifier, MrvTr.Application.Reports.ReportNotifier>();
builder.Services.AddScoped<MrvTr.Application.Plans.IPlanNotifier, MrvTr.Application.Plans.PlanNotifier>();
// Şifreleme anahtarları veritabanında: bulut sunucusu yeniden başlasa da oturumlar ve sıfırlama bağlantıları geçerli kalır
builder.Services.AddDataProtection().SetApplicationName("mrv-tr")
    .PersistKeysToDbContext<MrvTr.Infrastructure.Persistence.MrvTrDbContext>();

// H50: askıya alınan / parolası değişen kullanıcının açık oturumu en geç 1 dakikada düşer (güvenlik damgası denetimi)
builder.Services.Configure<Microsoft.AspNetCore.Identity.SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

// Çerez tabanlı kimlik: API olduğumuz için redirect yerine 401/403 döneriz
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "mrvtr.auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    if (!builder.Environment.IsDevelopment())
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    // Oturum süresi (dakika; varsayılan 8 saat): son işlemden bu kadar süre sonra oturum biter (kayan süre)
    options.ExpireTimeSpan = TimeSpan.FromMinutes(Math.Clamp(builder.Configuration.GetValue("Auth:SessionMinutes", 480), 1, 24 * 60));
    options.SlidingExpiration = true;
    // "Oturum ne zaman bitiyor?" sorgusu (/api/auth/session) oturumu uzatmaz; yoksa açık duran sekme oturumu hiç bitirmezdi
    static bool IsSessionQuery(HttpContext c) => c.Request.Path.StartsWithSegments("/api/auth/session");
    options.Events.OnCheckSlidingExpiration = ctx => { if (IsSessionQuery(ctx.HttpContext)) ctx.ShouldRenew = false; return Task.CompletedTask; };
    var validate = options.Events.OnValidatePrincipal;   // Identity'nin güvenlik damgası denetimi korunur
    options.Events.OnValidatePrincipal = async ctx => { await validate(ctx); if (IsSessionQuery(ctx.HttpContext)) ctx.ShouldRenew = false; };
    options.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    options.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
});

// React SPA ayrı origin'den çağırır → CORS (çerez için AllowCredentials)
const string SpaCorsPolicy = "spa";
builder.Services.AddCors(options => options.AddPolicy(SpaCorsPolicy, policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

var app = builder.Build();
ProductionGuards.Check(app);

// Veritabanı göçü ayrı bir kurulum adımı olarak: `dotnet MrvTr.Api.dll --migrate` göçleri uygular ve çıkar.
// Birden fazla sunucu aynı anda açılırken göçlerin çakışmaması için canlıda önerilen yol budur.
if (args.Contains("--migrate"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await DbSeeder.MigrateAsync(scope.ServiceProvider);
    app.Logger.LogInformation("Database migrations applied.");
    return;
}

// Belge deposu işletme komutları (KK-013, docs/operations.md):
//  --move-documents   veritabanındaki belge içeriklerini yapılandırılmış dış depoya (FileSystem / S3) taşır; yarıda kalırsa devam eder
//  --verify-documents her belgenin içeriğini okur ve SHA-256 parmak izini doğrular; sorun varsa çıkış kodu 1
if (args.Contains("--move-documents") || args.Contains("--verify-documents"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var store = scope.ServiceProvider.GetRequiredService<MrvTr.Application.Configuration.DocumentStore>();
    if (args.Contains("--move-documents"))
    {
        var (moved, skipped) = await store.MoveToStorageAsync(CancellationToken.None);
        app.Logger.LogInformation("Moved {Moved} documents to {Provider} storage; {Skipped} skipped (fingerprint mismatch, see errors above)",
            moved, store.Provider, skipped);
        if (skipped > 0) Environment.ExitCode = 1;
    }
    else
    {
        var (count, problems) = await store.VerifyAllAsync(CancellationToken.None);
        foreach (var p in problems) app.Logger.LogError("Document problem: {Problem}", p);
        app.Logger.LogInformation("Verified {Count} documents in {Provider} storage: {Problems} problems", count, store.Provider, problems.Count);
        if (problems.Count > 0) Environment.ExitCode = 1;
    }
    return;
}

var migrateOnStartup = app.Configuration.GetValue<bool>("Database:MigrateOnStartup");
var bootstrap = app.Configuration.GetSection("Bootstrap");
var provisionFirstCompany = bootstrap.GetValue<bool>("Enabled") || !string.IsNullOrEmpty(bootstrap["Password"]);
var seedDemoData = app.Configuration.GetValue<bool>("Database:SeedDemoData");
if (seedDemoData && app.Environment.IsProduction())
{
    // Canlı (Production) ortamda demo kurum / kullanıcı / parola ASLA oluşturulmaz. Demo sunucusu Demo ortamıyla çalışır
    // (ASPNETCORE_ENVIRONMENT=Demo). Göçlerin eskisi gibi çalışması için yalnız tohumlama atlanır.
    app.Logger.LogError("Database:SeedDemoData is ignored in the Production environment. Use ASPNETCORE_ENVIRONMENT=Demo for a demo server.");
    seedDemoData = false;
    migrateOnStartup = true;
}

// Geliştirmede: göçleri uygula + örnek veriyi tohumla
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // /openapi/v1.json
    await using var scope = app.Services.CreateAsyncScope();
    await DbSeeder.SeedAsync(scope.ServiceProvider);
    // sunum senaryosu (Rotterdam ziyaretleri, tank ölçümleri, V024 taslağı): yalnız açıkça istenince (Demo__Scenario=true)
    if (app.Configuration.GetValue<bool>("Demo:Scenario"))
        await MrvTr.Api.Hosting.DemoScenario.SeedAsync(scope.ServiceProvider);
}
else if (migrateOnStartup || provisionFirstCompany || seedDemoData)
{
    await using var scope = app.Services.CreateAsyncScope();
    if (migrateOnStartup)
        await DbSeeder.MigrateAsync(scope.ServiceProvider);
    // Demo kurulumu: veritabanı boşsa örnek kurum / kullanıcı / gemi verisi (Database__SeedDemoData=true, Production dışı)
    if (seedDemoData)
        await DbSeeder.SeedAsync(scope.ServiceProvider);
    if (provisionFirstCompany)
        await DbSeeder.BootstrapFirstCompanyAsync(scope.ServiceProvider, bootstrap);
}

// Boru hattının başı: gerçek istemci adresi + güvenlik başlıkları, takip numarası + beklenmeyen hata yakalama,
// ardından her isteğin tek satırlık özeti ("HTTP POST /api/... responded 200 in 12.3 ms")
app.UseSecurity();
app.UseErrorHandling();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment() || !app.Configuration.GetValue<bool>("Hosting:ExternalHttps"))
    app.UseHttpsRedirection();

if (Directory.Exists(app.Environment.WebRootPath))
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
}

app.UseCors(SpaCorsPolicy);
app.UseAuthentication();
app.UseAuthorization();
// Denetim izi: bu istekte yapılan her veritabanı değişikliği kullanıcı ve takip numarasıyla kaydedilir
app.Use(async (ctx, next) =>
{
    var audit = ctx.RequestServices.GetRequiredService<MrvTr.Infrastructure.Persistence.AuditContext>();
    audit.UserId = ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
    audit.RequestId = ctx.TraceIdentifier;
    await next();
});
app.UseRateLimiter();
app.UseOptimisticConcurrency();
app.Use(async (ctx, next) =>
{
    if (ctx.User.Identity?.IsAuthenticated == true
        && ctx.User.HasClaim(c => c.Type == MrvTr.Application.Configuration.ConfigService.MustChangePasswordClaim)
        && ctx.Request.Path.StartsWithSegments("/api")
        && !ctx.Request.Path.StartsWithSegments("/api/auth"))
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        await ctx.Response.WriteAsJsonAsync(new { message = "You must change your password before continuing." });
        return;
    }
    await next();
});
app.MapControllers();
app.MapHealth();

app.Run();

// Entegrasyon testleri (WebApplicationFactory<Program>) için erişilebilir olmalı
public partial class Program;
