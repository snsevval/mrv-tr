using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MrvTr.Infrastructure.Identity;

namespace MrvTr.Infrastructure.Persistence;

/// <summary>
/// Uygulamanın tek EF Core bağlamı. Identity tablolarını (kullanıcı/rol) içerir;
/// domain varlıkları (rapor Ek-E Tablo 69: Kurum, Gemi, Sorumluluk dönemi, Atama,
/// Rapor, Revizyon, Durum olayı, Hesaplama kaydı, Denetim izi …) sonraki
/// milestone'larda DbSet + yapılandırma olarak eklenecek.
/// </summary>
public class MrvTrDbContext : IdentityDbContext<ApplicationUser, IdentityRole, string>
{
    public MrvTrDbContext(DbContextOptions<MrvTrDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        // Entity yapılandırmaları (IEntityTypeConfiguration) buradan uygulanacak:
        // builder.ApplyConfigurationsFromAssembly(typeof(MrvTrDbContext).Assembly);
    }
}
