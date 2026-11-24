using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Domain.Activity;
using MrvTr.Infrastructure.Identity;

namespace MrvTr.Infrastructure.Persistence;

/// <summary>
/// Uygulamanın tek EF Core bağlamı. Identity (kullanıcı/rol) + domain varlıkları (rapor Ek-E).
/// Sonraki milestone'larda İzleme planı, Rapor, Revizyon, Durum olayı, Hesaplama kaydı,
/// Denetim izi vb. eklenecek.
/// </summary>
public class MrvTrDbContext : IdentityDbContext<ApplicationUser, IdentityRole, string>
{
    public MrvTrDbContext(DbContextOptions<MrvTrDbContext> options) : base(options)
    {
    }

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Ship> Ships => Set<Ship>();
    public DbSet<ResponsibilityPeriod> ResponsibilityPeriods => Set<ResponsibilityPeriod>();
    public DbSet<VerifierAssignment> VerifierAssignments => Set<VerifierAssignment>();
    public DbSet<VerifierAuthorization> VerifierAuthorizations => Set<VerifierAuthorization>();
    public DbSet<Voyage> Voyages => Set<Voyage>();
    public DbSet<FuelEntry> FuelEntries => Set<FuelEntry>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Organization>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.ImoCompanyNumber).HasMaxLength(20);
        });

        builder.Entity<Ship>(e =>
        {
            e.Property(x => x.Imo).HasMaxLength(10).IsRequired();
            e.HasIndex(x => x.Imo).IsUnique();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.ShipType).HasMaxLength(100);
            e.Property(x => x.Flag).HasMaxLength(100);
        });

        builder.Entity<ResponsibilityPeriod>(e =>
        {
            e.HasOne(x => x.Ship).WithMany().HasForeignKey(x => x.ShipId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ShipId, x.CompanyId, x.StartDate });
        });

        builder.Entity<VerifierAssignment>(e =>
        {
            e.HasOne(x => x.Ship).WithMany().HasForeignKey(x => x.ShipId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Verifier).WithMany().HasForeignKey(x => x.VerifierId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ShipId, x.VerifierId, x.Regime });
        });

        builder.Entity<VerifierAuthorization>(e =>
        {
            e.HasOne(x => x.Verifier).WithMany().HasForeignKey(x => x.VerifierId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.VerifierId, x.Regime, x.Status });
        });

        builder.Entity<Voyage>(e =>
        {
            e.HasOne(x => x.Ship).WithMany().HasForeignKey(x => x.ShipId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.DeparturePort).HasMaxLength(50);
            e.Property(x => x.ArrivalPort).HasMaxLength(50);
            e.Property(x => x.DistanceNm).HasPrecision(12, 2);
            e.Property(x => x.SeaHours).HasPrecision(10, 2);
            e.HasIndex(x => new { x.ShipId, x.DepartureDate });
        });

        builder.Entity<FuelEntry>(e =>
        {
            e.HasOne(x => x.Voyage).WithMany(v => v.FuelEntries).HasForeignKey(x => x.VoyageId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.FuelKey).HasMaxLength(20).IsRequired();
            e.Property(x => x.Machine).HasMaxLength(60);
            e.Property(x => x.Category).HasMaxLength(30);
            e.Property(x => x.Mass).HasPrecision(14, 4);
        });

        builder.Entity<ApplicationUser>(e =>
        {
            e.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.FullName).HasMaxLength(200);
        });
    }
}
