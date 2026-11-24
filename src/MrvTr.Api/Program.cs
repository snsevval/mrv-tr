using MrvTr.Infrastructure;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Yapılandırılmış loglama (iş verisinden ayrı — rapor NG-012)
builder.Host.UseSerilog((context, cfg) => cfg
    .ReadFrom.Configuration(context.Configuration)
    .WriteTo.Console());

builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Altyapı: EF Core (PostgreSQL) + Identity
builder.Services.AddInfrastructure(builder.Configuration);

// React SPA ayrı bir origin'den çağırır → CORS
const string SpaCorsPolicy = "spa";
builder.Services.AddCors(options => options.AddPolicy(SpaCorsPolicy, policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // OpenAPI/Swagger dokümanı: /openapi/v1.json
}

app.UseHttpsRedirection();
app.UseCors(SpaCorsPolicy);
app.UseAuthorization();
app.MapControllers();

app.Run();

// Entegrasyon testleri (WebApplicationFactory<Program>) için erişilebilir olmalı
public partial class Program;
