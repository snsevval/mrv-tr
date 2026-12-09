using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Domain.Activity;
using MrvTr.Domain.Emissions;
using MrvTr.Domain.Monitoring;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Identity;

namespace MrvTr.Infrastructure.Persistence;

/// <summary>
/// Uygulamanın tek EF Core bağlamı. Identity (kullanıcı/rol) + domain varlıkları (rapor Ek-E).
/// Sonraki milestone'larda İzleme planı, Rapor, Revizyon, Durum olayı, Hesaplama kaydı,
/// Denetim izi vb. eklenecek.
/// </summary>
public class MrvTrDbContext : IdentityDbContext<ApplicationUser, IdentityRole, string>, Microsoft.AspNetCore.DataProtection.EntityFrameworkCore.IDataProtectionKeyContext
{
    private readonly AuditContext? audit;

    public MrvTrDbContext(DbContextOptions<MrvTrDbContext> options, AuditContext? audit = null) : base(options)
    {
        this.audit = audit;
    }

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Ship> Ships => Set<Ship>();
    public DbSet<ResponsibilityPeriod> ResponsibilityPeriods => Set<ResponsibilityPeriod>();
    public DbSet<ShipReleaseRequest> ShipReleaseRequests => Set<ShipReleaseRequest>();
    public DbSet<ConfigCompany> ConfigCompanies => Set<ConfigCompany>();
    // oturum çerezi / sıfırlama bağlantısı şifreleme anahtarları (sunucu yeniden başlayınca oturumlar düşmesin)
    public DbSet<Microsoft.AspNetCore.DataProtection.EntityFrameworkCore.DataProtectionKey> DataProtectionKeys => Set<Microsoft.AspNetCore.DataProtection.EntityFrameworkCore.DataProtectionKey>();
    public DbSet<StoredDocument> StoredDocuments => Set<StoredDocument>();
    public DbSet<UserRegistration> UserRegistrations => Set<UserRegistration>();
    public DbSet<VerifierAssignment> VerifierAssignments => Set<VerifierAssignment>();
    public DbSet<VerifierAuthorization> VerifierAuthorizations => Set<VerifierAuthorization>();
    public DbSet<VerifierAccreditation> VerifierAccreditations => Set<VerifierAccreditation>();
    public DbSet<MrvTr.Domain.Reporting.ReportFinding> ReportFindings => Set<MrvTr.Domain.Reporting.ReportFinding>();
    public DbSet<MrvTr.Domain.Reporting.VerificationReport> VerificationReports => Set<MrvTr.Domain.Reporting.VerificationReport>();
    public DbSet<MrvTr.Domain.Reporting.InitialComplianceBalance> InitialComplianceBalances => Set<MrvTr.Domain.Reporting.InitialComplianceBalance>();
    public DbSet<AccreditationStatusEvent> AccreditationStatusEvents => Set<AccreditationStatusEvent>();
    public DbSet<AccountEvent> AccountEvents => Set<AccountEvent>();
    public DbSet<UserMessage> UserMessages => Set<UserMessage>();
    public DbSet<MrvTr.Infrastructure.Email.OutgoingEmail> OutgoingEmails => Set<MrvTr.Infrastructure.Email.OutgoingEmail>();
    public DbSet<ScheduledNotice> ScheduledNotices => Set<ScheduledNotice>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<Voyage> Voyages => Set<Voyage>();
    public DbSet<Port> Ports => Set<Port>();
    public DbSet<FuelEntry> FuelEntries => Set<FuelEntry>();
    public DbSet<TankSounding> TankSoundings => Set<TankSounding>();
    public DbSet<BunkerDelivery> BunkerDeliveries => Set<BunkerDelivery>();
    public DbSet<VoyageDraft> VoyageDrafts => Set<VoyageDraft>();
    public DbSet<VoyageDraftField> VoyageDraftFields => Set<VoyageDraftField>();
    public DbSet<RegimeProfile> RegimeProfiles => Set<RegimeProfile>();
    public DbSet<InputSnapshot> InputSnapshots => Set<InputSnapshot>();
    public DbSet<CalculationRecord> CalculationRecords => Set<CalculationRecord>();
    public DbSet<AnnualEmission> AnnualEmissions => Set<AnnualEmission>();
    public DbSet<MonitoringPlan> MonitoringPlans => Set<MonitoringPlan>();
    public DbSet<MonitoringPlanEvent> MonitoringPlanEvents => Set<MonitoringPlanEvent>();
    public DbSet<MonitoringPlanDocumentVersion> MonitoringPlanDocumentVersions => Set<MonitoringPlanDocumentVersion>();
    public DbSet<EmissionReport> EmissionReports => Set<EmissionReport>();
    public DbSet<EmissionReportEvent> EmissionReportEvents => Set<EmissionReportEvent>();
    public DbSet<MeasurementEquipment> MeasurementEquipment => Set<MeasurementEquipment>();
    public DbSet<EmissionSource> EmissionSources => Set<EmissionSource>();
    public DbSet<VerifierPartnership> VerifierPartnerships => Set<VerifierPartnership>();
    public DbSet<VerifierPartnershipEvent> VerifierPartnershipEvents => Set<VerifierPartnershipEvent>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Config › Companies: hesap içinde Company ID (Ref) benzersiz · belgeler sahibine göre aranır
        builder.Entity<ConfigCompany>().HasIndex(c => new { c.AccountId, c.Ref }).IsUnique();
        builder.Entity<StoredDocument>().HasIndex(d => new { d.OrgId, d.OwnerType, d.OwnerKey });
        builder.Entity<StoredDocument>().Property(d => d.StorageKey).HasMaxLength(64);
        builder.Entity<StoredDocument>().HasIndex(d => d.StorageKey).IsUnique();
        builder.Entity<StoredDocument>().Property(d => d.Sha256).HasMaxLength(64);
        base.OnModelCreating(builder);

        // Denetim izi: kayda ve zamana göre sorgulanır
        builder.Entity<AuditEntry>(e =>
        {
            e.Property(x => x.Changes).HasColumnType("jsonb");
            e.Property(x => x.EntityType).HasMaxLength(200);
            e.Property(x => x.EntityId).HasMaxLength(200);
            e.Property(x => x.Action).HasMaxLength(20);
            e.Property(x => x.RequestId).HasMaxLength(64);
            e.HasIndex(x => new { x.EntityType, x.EntityId });
            e.HasIndex(x => x.At);
        });

        // Zamanlanmış bildirimler: anahtar tekil (aynı hatırlatma ikinci kez gitmez)
        builder.Entity<ScheduledNotice>(e => { e.HasKey(x => x.Key); e.Property(x => x.Key).HasMaxLength(200); });

        // E-posta kuyruğu (outbox): gönderici yalnız bekleyenleri sırayla okur
        builder.Entity<MrvTr.Infrastructure.Email.OutgoingEmail>(e =>
        {
            e.Property(x => x.To).HasMaxLength(320);
            e.Property(x => x.Subject).HasMaxLength(1000);
            e.Property(x => x.LastError).HasMaxLength(1000);
            e.HasIndex(x => new { x.SentAt, x.NextAttemptAt });
        });

        builder.Entity<Organization>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.ImoCompanyNumber).HasMaxLength(20);
            e.Property(x => x.Address).HasMaxLength(500);
            e.Property(x => x.City).HasMaxLength(200);
            e.Property(x => x.Country).HasMaxLength(100);
            e.Property(x => x.PrincipalPlaceOfBusiness).HasMaxLength(200);
            e.Property(x => x.Logo).HasMaxLength(400_000);
            e.HasOne(x => x.ParentOrganization).WithMany().HasForeignKey(x => x.ParentOrganizationId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Nab).HasMaxLength(200);
            e.Property(x => x.AccreditationNumber).HasMaxLength(100);
        });

        builder.Entity<Ship>(e =>
        {
            e.Property(x => x.Imo).HasMaxLength(10).IsRequired();
            e.HasIndex(x => x.Imo).IsUnique();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.ShipType).HasMaxLength(100);
            e.Property(x => x.Flag).HasMaxLength(100);
            // Künye (KK-011). Uzunluklar arayüz sınırlarının iki katı: eski JSON'dan aktarılan değer kırpılmasın
            foreach (var (name, max) in new (string, int)[]
            {
                (nameof(Ship.PortOfRegistry), 200), (nameof(Ship.HomePort), 200), (nameof(Ship.PscShipType), 200),
                (nameof(Ship.ClassificationSociety), 200), (nameof(Ship.IceClass), 100), (nameof(Ship.TechnicalEfficiencyType), 20),
                (nameof(Ship.OtherCharacteristics), 4000), (nameof(Ship.OwnerNumber), 40), (nameof(Ship.OwnerName), 400),
                (nameof(Ship.OwnerTaxNumber), 80), (nameof(Ship.OwnerContactPerson), 200), (nameof(Ship.OwnerEmail), 200),
                (nameof(Ship.OwnerPhone), 80), (nameof(Ship.OwnerAddress), 400), (nameof(Ship.OwnerCity), 200),
                (nameof(Ship.OwnerCountry), 200), (nameof(Ship.OwnerPrincipalPlaceOfBusiness), 200),
            })
                e.Property(name).HasMaxLength(max);
            e.Property(x => x.GrossTonnage).HasPrecision(12, 2);
            e.Property(x => x.Deadweight).HasPrecision(12, 2);
            e.Property(x => x.TechnicalEfficiencyValue).HasPrecision(12, 4);
        });

        builder.Entity<UserRegistration>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.Telephone).HasMaxLength(40);
            e.Property(x => x.Address).HasMaxLength(500);
            e.Property(x => x.City).HasMaxLength(200);
            e.Property(x => x.Country).HasMaxLength(100);
            e.Property(x => x.TokenHash).HasMaxLength(64);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.Email);
        });

        builder.Entity<ResponsibilityPeriod>(e =>
        {
            e.HasOne(x => x.Ship).WithMany().HasForeignKey(x => x.ShipId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ShipId, x.CompanyId, x.StartDate });
            e.HasIndex(x => new { x.ShipId, x.Scope });
        });

        builder.Entity<VerifierAssignment>(e =>
        {
            e.HasOne(x => x.Ship).WithMany().HasForeignKey(x => x.ShipId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Verifier).WithMany().HasForeignKey(x => x.VerifierId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ShipId, x.VerifierId, x.Regime });
        });

        builder.Entity<VerifierAccreditation>(e =>
        {
            e.HasOne(x => x.Verifier).WithMany().HasForeignKey(x => x.VerifierId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Number).HasMaxLength(100).IsRequired();
            e.Property(x => x.Nab).HasMaxLength(200).IsRequired();
            e.Property(x => x.Observations).HasMaxLength(2000);
            e.HasMany(x => x.Events).WithOne().HasForeignKey(x => x.AccreditationId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.VerifierId, x.IsActive });
        });
        builder.Entity<MrvTr.Domain.Reporting.ReportFinding>(e =>
        {
            e.HasOne<MrvTr.Domain.Reporting.EmissionReport>().WithMany().HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.RegulationReference).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(4000).IsRequired();
            e.Property(x => x.ReportedBy).HasMaxLength(256);
            e.Property(x => x.EditedBy).HasMaxLength(256);
            e.Property(x => x.RequestedAction).HasMaxLength(2000);
            e.Property(x => x.ReportedByType).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.ReportedByOrg).HasMaxLength(256);
            e.HasOne<MrvTr.Domain.Activity.Voyage>().WithMany().HasForeignKey(x => x.VoyageId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.VoyageId);
            e.HasIndex(x => new { x.ReportId, x.Number }).IsUnique();
        });
        builder.Entity<MrvTr.Domain.Reporting.VerificationReport>(e =>
        {
            e.HasOne<MrvTr.Domain.Reporting.EmissionReport>().WithMany().HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ReportId, x.Version }).IsUnique();
            foreach (var p in new[] { "CreatedBy", "EditedBy", "EntityName", "VrSignatory", "DocSignatory" }) e.Property(p).HasMaxLength(256);
            e.Property(x => x.MpReference).HasMaxLength(100);
            e.Property(x => x.ErReference).HasMaxLength(100);
            e.Property(x => x.StandardsUsed).HasMaxLength(500);
            e.Property(x => x.LeadAuditor).HasMaxLength(500);
            e.Property(x => x.Auditors).HasMaxLength(1000);
        });
        builder.Entity<MrvTr.Domain.Reporting.InitialComplianceBalance>(e =>
        {
            e.HasOne<MrvTr.Domain.Reporting.EmissionReport>().WithMany().HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ReportId, x.Version }).IsUnique();
            e.Property(x => x.CreatedBy).HasMaxLength(256);
            e.Property(x => x.EntityName).HasMaxLength(256);
            e.Property(x => x.Observations).HasMaxLength(2000);
        });
        builder.Entity<AccreditationStatusEvent>(e =>
        {
            e.Property(x => x.UserName).HasMaxLength(256);
            e.Property(x => x.Entity).HasMaxLength(40);
        });
        // H50: hesap işlemleri denetim kaydı
        builder.Entity<AccountEvent>(e =>
        {
            e.Property(x => x.UserId).HasMaxLength(450);
            e.Property(x => x.Action).HasMaxLength(40);
            e.Property(x => x.ByUserName).HasMaxLength(256);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.HasIndex(x => new { x.UserId, x.At });
        });
        // H19 / H67: mesaj panosu ve duyurular
        builder.Entity<UserMessage>(e =>
        {
            e.Property(x => x.UserId).HasMaxLength(450);
            e.Property(x => x.Text).HasMaxLength(2000);
            e.Property(x => x.Link).HasMaxLength(300);
            e.HasIndex(x => new { x.UserId, x.DismissedAt, x.CreatedAt });
        });
        builder.Entity<Announcement>(e =>
        {
            e.Property(x => x.Text).HasMaxLength(2000);
            e.Property(x => x.Audience).HasMaxLength(40);
            e.Property(x => x.ByUserName).HasMaxLength(256);
        });

        builder.Entity<VerifierAuthorization>(e =>
        {
            e.HasOne(x => x.Verifier).WithMany().HasForeignKey(x => x.VerifierId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.VerifierId, x.Regime, x.Status });
        });

        builder.Entity<Port>(e =>
        {
            e.HasKey(x => x.Locode);
            e.Property(x => x.Locode).HasMaxLength(5);
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.NameAscii).HasMaxLength(100);
            e.Property(x => x.CountryCode).HasMaxLength(2);
            e.Property(x => x.Latitude).HasPrecision(8, 4);
            e.Property(x => x.Longitude).HasPrecision(8, 4);
            e.HasIndex(x => new { x.CountryCode, x.NameAscii });
        });

        builder.Entity<Voyage>(e =>
        {
            e.HasOne(x => x.Ship).WithMany().HasForeignKey(x => x.ShipId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.DeparturePort).HasMaxLength(50);
            e.Property(x => x.ArrivalPort).HasMaxLength(50);
            e.Property(x => x.DepartureTime).HasMaxLength(5);
            e.Property(x => x.ArrivalTime).HasMaxLength(5);
            e.Property(x => x.PortActivity).HasMaxLength(32);
            e.Property(x => x.PortCountry).HasMaxLength(2);
            e.Property(x => x.DistanceNm).HasPrecision(12, 2);
            e.Property(x => x.SeaHours).HasPrecision(10, 2);
            e.Property(x => x.ChangeReason).HasMaxLength(500);
            e.Property(x => x.VoyageNo).HasMaxLength(30);
            e.HasIndex(x => new { x.ShipId, x.DepartureDate });
        });

        builder.Entity<TankSounding>(e =>
        {
            e.HasOne(x => x.Ship).WithMany().HasForeignKey(x => x.ShipId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.FuelKey).HasMaxLength(20).IsRequired();
            e.Property(x => x.RobTonnes).HasPrecision(14, 4);
            e.Property(x => x.Source).HasMaxLength(100);
            e.Property(x => x.Reference).HasMaxLength(100);
            e.HasIndex(x => new { x.ShipId, x.MeasuredAt });
        });

        builder.Entity<BunkerDelivery>(e =>
        {
            e.HasOne(x => x.Ship).WithMany().HasForeignKey(x => x.ShipId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.PortLocode).HasMaxLength(10);
            e.Property(x => x.FuelKey).HasMaxLength(20).IsRequired();
            e.Property(x => x.MassTonnes).HasPrecision(14, 4);
            e.Property(x => x.DocumentNo).HasMaxLength(60);
            e.HasIndex(x => new { x.ShipId, x.DeliveredAt });
        });

        builder.Entity<VoyageDraft>(e =>
        {
            e.HasOne(x => x.Ship).WithMany().HasForeignKey(x => x.ShipId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.VoyageNo).HasMaxLength(30);
            e.Property(x => x.Connection).HasMaxLength(100);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.PreparedByName).HasMaxLength(200);
            e.Property(x => x.ApprovedByName).HasMaxLength(200);
            e.HasMany(x => x.Fields).WithOne(f => f.Draft).HasForeignKey(f => f.VoyageDraftId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.CompanyId, x.Status });
        });

        builder.Entity<VoyageDraftField>(e =>
        {
            e.Property(x => x.Key).HasMaxLength(30);
            e.Property(x => x.Value).HasMaxLength(60);
            e.Property(x => x.Source).HasMaxLength(20);
            e.Property(x => x.SourceDetail).HasMaxLength(200);
            e.Property(x => x.Status).HasMaxLength(20);
        });

        builder.Entity<FuelEntry>(e =>
        {
            e.HasOne(x => x.Voyage).WithMany(v => v.FuelEntries).HasForeignKey(x => x.VoyageId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.FuelKey).HasMaxLength(20).IsRequired();
            e.Property(x => x.Machine).HasMaxLength(60);
            e.Property(x => x.Category).HasMaxLength(30);
            e.Property(x => x.PortActivity).HasMaxLength(32);
            e.Property(x => x.Mass).HasPrecision(14, 4);
        });

        builder.Entity<RegimeProfile>(e =>
        {
            e.Property(x => x.RuleVersion).HasMaxLength(40);
            e.Property(x => x.MethodVersion).HasMaxLength(40);
            e.Property(x => x.FactorSource).HasMaxLength(120);
            e.Property(x => x.PreparedBy).HasMaxLength(100);
            e.Property(x => x.ApprovedBy).HasMaxLength(100);
            e.Property(x => x.GwpCh4).HasPrecision(8, 2);
            e.Property(x => x.GwpN2o).HasPrecision(8, 2);
            e.Property(x => x.Status).HasDefaultValue(ProfileStatus.Approved).HasSentinel(0);
            e.Property(x => x.RejectReason).HasMaxLength(1000);
            e.Property(x => x.LegalBasis).HasMaxLength(500);
            e.Property(x => x.ParametersJson).HasColumnType("jsonb");
            e.HasIndex(x => new { x.Regime, x.Version }).IsUnique();
        });

        builder.Entity<InputSnapshot>(e =>
        {
            e.Property(x => x.Hash).HasMaxLength(64);
            // Payload: değişmez JSON (uzun) — kısıtsız metin
        });

        builder.Entity<AnnualEmission>(e =>
        {
            e.HasOne(x => x.Ship).WithMany().HasForeignKey(x => x.ShipId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ShipId, x.CompanyId, x.Period }).IsUnique();
        });

        builder.Entity<CalculationRecord>(e =>
        {
            e.HasOne(x => x.Voyage).WithMany().HasForeignKey(x => x.VoyageId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.RegimeProfile).WithMany().HasForeignKey(x => x.RegimeProfileId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.InputSnapshot).WithMany().HasForeignKey(x => x.InputSnapshotId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Total).HasPrecision(18, 6);
            e.Property(x => x.ScopeNote).HasMaxLength(200);
            e.HasIndex(x => new { x.VoyageId, x.Regime });
            // sefer × rejim için tek güncel hesap
            e.HasIndex(x => new { x.VoyageId, x.Regime }, "IX_CalculationRecords_Current").IsUnique().HasFilter("\"IsCurrent\"");
        });

        builder.Entity<MonitoringPlan>(e =>
        {
            e.HasOne(x => x.Ship).WithMany().HasForeignKey(x => x.ShipId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Title).HasMaxLength(200);
            e.HasIndex(x => new { x.ShipId, x.Regime, x.Version });
        });

        builder.Entity<MonitoringPlan>().Property(x => x.SectionsJson).HasColumnType("jsonb");

        builder.Entity<MonitoringPlanDocumentVersion>(e =>
        {
            e.HasOne(x => x.MonitoringPlan).WithMany(p => p.DocumentVersions).HasForeignKey(x => x.MonitoringPlanId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.UserId).HasMaxLength(450);
            e.Property(x => x.UserName).HasMaxLength(200);
            e.Property(x => x.EntityName).HasMaxLength(200);
            e.Property(x => x.Observations).HasMaxLength(1000);
            e.Property(x => x.ContentJson).HasColumnType("jsonb");
            e.HasIndex(x => new { x.MonitoringPlanId, x.Number }).IsUnique();
        });

        builder.Entity<MonitoringPlanEvent>(e =>
        {
            e.HasOne(x => x.MonitoringPlan).WithMany(p => p.Events).HasForeignKey(x => x.MonitoringPlanId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Trigger).HasMaxLength(40);
            e.Property(x => x.ActorOrgName).HasMaxLength(200);
            e.Property(x => x.ActorUserId).HasMaxLength(450);
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasIndex(x => new { x.MonitoringPlanId, x.At });
        });

        builder.Entity<EmissionReport>(e =>
        {
            e.HasOne(x => x.Ship).WithMany().HasForeignKey(x => x.ShipId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Total).HasPrecision(18, 6);
            e.Ignore(x => x.IsEditable);
            e.HasIndex(x => new { x.ShipId, x.Regime, x.Period });
        });

        builder.Entity<EmissionReportEvent>(e =>
        {
            e.HasOne(x => x.EmissionReport).WithMany(r => r.Events).HasForeignKey(x => x.EmissionReportId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Trigger).HasMaxLength(40);
            e.Property(x => x.StepCode).HasMaxLength(8);
            e.Property(x => x.ActorOrgName).HasMaxLength(200);
            e.Property(x => x.ActorUserId).HasMaxLength(450);
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasIndex(x => new { x.EmissionReportId, x.At });
        });

        builder.Entity<MeasurementEquipment>(e =>
        {
            e.ToTable("MeasurementEquipment", table => table.HasCheckConstraint("CK_MeasurementEquipment_OneOwner",
                """("EmissionReportId" IS NULL) <> ("MonitoringPlanId" IS NULL)"""));
            e.HasOne<EmissionReport>().WithMany().HasForeignKey(x => x.EmissionReportId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<MonitoringPlan>().WithMany().HasForeignKey(x => x.MonitoringPlanId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.AppliedTo).HasMaxLength(200);
            e.Property(x => x.TechnicalDescription).HasMaxLength(2000);
        });

        builder.Entity<EmissionSource>(e =>
        {
            e.ToTable("EmissionSources", table => table.HasCheckConstraint("CK_EmissionSources_OneOwner",
                """("EmissionReportId" IS NULL) <> ("MonitoringPlanId" IS NULL)"""));
            e.HasOne<EmissionReport>().WithMany().HasForeignKey(x => x.EmissionReportId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<MonitoringPlan>().WithMany().HasForeignKey(x => x.MonitoringPlanId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Number).HasMaxLength(100);
            e.Property(x => x.Identification).HasMaxLength(200);
            e.Property(x => x.SourceClass).HasMaxLength(200);
            e.Property(x => x.FuelTypes).HasMaxLength(1000);
            e.Property(x => x.MonitoringMethod).HasMaxLength(200);
            e.Property(x => x.EquipmentDescription).HasMaxLength(1000);
            e.Property(x => x.Uncertainty).HasMaxLength(100);
            e.Property(x => x.TechnicalDescription).HasMaxLength(2000);
            e.Property(x => x.SourceType).HasMaxLength(100).HasDefaultValue("");
            e.Property(x => x.Name).HasMaxLength(200).HasDefaultValue("");
            e.Property(x => x.IdentificationNumber).HasMaxLength(100).HasDefaultValue("");
            e.Property(x => x.RatingPower).HasPrecision(12, 2);
            e.Property(x => x.Sfoc).HasPrecision(10, 2);
            e.Property(x => x.UncertaintyBasis).HasMaxLength(100).HasDefaultValue("");
        });

        builder.Entity<VerifierPartnership>(e =>
        {
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Verifier).WithMany().HasForeignKey(x => x.VerifierId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.CompanyRef).HasMaxLength(64);
            e.Property(x => x.CompanyName).HasMaxLength(200);
            e.Property(x => x.VerifierNumber).HasMaxLength(20);
            e.Property(x => x.VerifierName).HasMaxLength(200);
            e.Property(x => x.VerifierCountry).HasMaxLength(100);
            e.Property(x => x.Accreditation).HasMaxLength(40);
            e.Property(x => x.CompanyNature).HasMaxLength(100);
            e.Property(x => x.CompanyAddress).HasMaxLength(500);
            e.Property(x => x.CompanyPpb).HasMaxLength(200);
            e.Property(x => x.RequestedByUserId).HasMaxLength(450);
            e.Property(x => x.CompanyNumber).HasMaxLength(20);
            e.Property(x => x.CompanyCountry).HasMaxLength(100);
            e.Property(x => x.AccreditationNumber).HasMaxLength(40);
            e.Property(x => x.Nab).HasMaxLength(200);
            e.Property(x => x.Observation).HasMaxLength(1000);
            e.HasIndex(x => new { x.CompanyId, x.CompanyRef });
            e.HasIndex(x => new { x.VerifierId, x.Status });
        });

        builder.Entity<VerifierPartnershipEvent>(e =>
        {
            e.HasOne(x => x.Partnership).WithMany(p => p.Events).HasForeignKey(x => x.PartnershipId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.UserId).HasMaxLength(450);
            e.Property(x => x.UserName).HasMaxLength(200);
            e.Property(x => x.Entity).HasMaxLength(20);
            e.Property(x => x.Action).HasMaxLength(20);
            e.Property(x => x.Observation).HasMaxLength(1000);
            e.HasIndex(x => new { x.PartnershipId, x.At });
        });

        builder.Entity<ApplicationUser>(e =>
        {
            e.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.FullName).HasMaxLength(200);
        });
    }

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    // Genel denetim izi: her kayıtta değişiklikler aynı işlemle AuditEntries'e yazılır (Audit.cs). Toplu güncelleme / silme
    // (ExecuteUpdate / ExecuteDelete) ve ham SQL değişiklik izleyicisinden geçmez; bunlar gerekiyorsa açıkça kaydedilir.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AuditEntries.AddRange(AuditTrail.Collect(ChangeTracker, audit));
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        AuditEntries.AddRange(AuditTrail.Collect(ChangeTracker, audit));
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
