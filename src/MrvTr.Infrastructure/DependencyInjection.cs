using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Infrastructure;

/// <summary>
/// Altyapı katmanının DI kaydı: EF Core (PostgreSQL) + Identity.
/// Web katmanı Program.cs içinde <c>AddInfrastructure(Configuration)</c> çağırır.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default tanımlı değil (appsettings.json).");

        services.AddDbContext<MrvTrDbContext>(options => options.UseNpgsql(connectionString));

        // Identity çekirdeği — tam kimlik/oturum akışı (giriş, cookie, yetki politikaları) M1'de genişletilecek.
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequiredLength = 8;
                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<MrvTrDbContext>();

        return services;
    }
}
