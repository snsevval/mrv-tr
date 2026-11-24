using MrvTr.Infrastructure;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Yapılandırılmış loglama (iş verisinden ayrı tutulur — rapor NG-012)
builder.Host.UseSerilog((context, cfg) => cfg
    .ReadFrom.Configuration(context.Configuration)
    .WriteTo.Console());

builder.Services.AddControllersWithViews();

// Altyapı: EF Core (PostgreSQL) + Identity
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// Entegrasyon testleri (WebApplicationFactory<Program>) için erişilebilir olmalı
public partial class Program;
