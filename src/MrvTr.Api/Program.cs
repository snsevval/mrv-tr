using Microsoft.AspNetCore.DataProtection;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using MrvTr.Infrastructure;
using MrvTr.Infrastructure.Persistence;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Yapılandırılmış loglama (iş verisinden ayrı — rapor NG-012)
builder.Host.UseSerilog((context, cfg) => cfg
    .ReadFrom.Configuration(context.Configuration)
    .WriteTo.Console());

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

// Altyapı: EF Core (PostgreSQL) + Identity
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<MrvTr.Api.Services.EmailSender>();
builder.Services.AddScoped<MrvTr.Api.Services.MessageBoard>();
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
// B26: canlıda e-posta bağlantılarının adresi açıkça tanımlanmalı (tanımsızsa isteğin adresi kullanılır)
if (!app.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(app.Configuration["App:PublicUrl"]))
    app.Logger.LogWarning("App:PublicUrl is not configured; email links will use the request address. Set App__PublicUrl in production.");
var migrateOnStartup = app.Configuration.GetValue<bool>("Database:MigrateOnStartup");
var bootstrap = app.Configuration.GetSection("Bootstrap");
var provisionFirstCompany = bootstrap.GetValue<bool>("Enabled") || !string.IsNullOrEmpty(bootstrap["Password"]);

// Geliştirmede: göçleri uygula + örnek veriyi tohumla
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // /openapi/v1.json
    await using var scope = app.Services.CreateAsyncScope();
    await DbSeeder.SeedAsync(scope.ServiceProvider);
}
else if (migrateOnStartup || provisionFirstCompany || app.Configuration.GetValue<bool>("Database:SeedDemoData"))
{
    await using var scope = app.Services.CreateAsyncScope();
    if (migrateOnStartup)
        await DbSeeder.MigrateAsync(scope.ServiceProvider);
    // Demo kurulumu: veritabanı boşsa örnek kurum / kullanıcı / gemi verisi (Database__SeedDemoData=true)
    if (app.Configuration.GetValue<bool>("Database:SeedDemoData"))
        await DbSeeder.SeedAsync(scope.ServiceProvider);
    if (provisionFirstCompany)
        await DbSeeder.BootstrapFirstCompanyAsync(scope.ServiceProvider, bootstrap);
}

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
app.Use(async (ctx, next) =>
{
    if (ctx.User.Identity?.IsAuthenticated == true
        && ctx.User.HasClaim(c => c.Type == MrvTr.Api.Controllers.ConfigController.MustChangePasswordClaim)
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

app.Run();

// Entegrasyon testleri (WebApplicationFactory<Program>) için erişilebilir olmalı
public partial class Program;
