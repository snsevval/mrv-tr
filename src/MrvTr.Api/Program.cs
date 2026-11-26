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

// Çerez tabanlı kimlik: API olduğumuz için redirect yerine 401/403 döneriz
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "mrvtr.auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    if (!builder.Environment.IsDevelopment())
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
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
else if (migrateOnStartup || provisionFirstCompany)
{
    await using var scope = app.Services.CreateAsyncScope();
    if (migrateOnStartup)
        await DbSeeder.MigrateAsync(scope.ServiceProvider);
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
app.MapControllers();

app.Run();

// Entegrasyon testleri (WebApplicationFactory<Program>) için erişilebilir olmalı
public partial class Program;
