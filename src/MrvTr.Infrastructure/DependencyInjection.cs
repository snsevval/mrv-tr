using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Infrastructure;

/// <summary>
/// Altyapı katmanının DI kaydı: EF Core (PostgreSQL) + ASP.NET Identity (kullanıcı/rol/oturum).
/// Çerez (cookie) ayarları ve kimlik doğrulama şeması Web (API) katmanında yapılandırılır.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default is not defined (appsettings.json).");

        services.AddDbContext<MrvTrDbContext>(options => options.UseNpgsql(connectionString));

        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.Password.RequiredLength = 8;
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedAccount = false;
            })
            .AddEntityFrameworkStores<MrvTrDbContext>()
            .AddDefaultTokenProviders();

        // Denetim izi: isteği yapan (Api her istekte doldurur)
        services.AddScoped<AuditContext>();

        // Yüklenen dosyaların virüs taraması (Security:ClamAv:Host tanımlıysa)
        services.AddSingleton<MrvTr.Infrastructure.Files.IVirusScanner, MrvTr.Infrastructure.Files.ClamAvScanner>();
        // Belge içeriğinin durduğu yer: Storage:Documents:Provider (Database / FileSystem / S3), KK-013
        services.AddSingleton(sp => MrvTr.Infrastructure.Files.DocumentStorageFactory.Create(sp.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()));

        // E-posta: taşıyıcı (SMTP) + kuyruğu gönderen arka plan işçisi
        services.AddSingleton<MrvTr.Infrastructure.Email.IEmailTransport, MrvTr.Infrastructure.Email.SmtpEmailTransport>();
        services.AddHostedService<MrvTr.Infrastructure.Email.EmailDispatcher>();

        return services;
    }
}
