using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Domain;
using MrvTr.Domain.Emissions;
using MrvTr.Infrastructure.Identity;

namespace MrvTr.Infrastructure.Persistence;

/// <summary>
/// Geliştirme ortamı için örnek veri. Amaç: "kim neyi görür"ü gösterebilmek —
/// iki ayrı şirket, bir doğrulayıcı (yalnız bazı gemilere atanmış), yetkili idare ve sistem yönetimi.
/// Tüm kullanıcıların parolası: Deneme!123
/// </summary>
public static class DbSeeder
{
    public const string DefaultPassword = "Deneme!123";

    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<MrvTrDbContext>();
        await db.Database.MigrateAsync();

        // --- Rejim profilleri (sürümlü kural kümesi; idempotent — kurumlar tohumlu olsa da ekle) ---
        if (!await db.RegimeProfiles.AnyAsync())
        {
            var profileStart = new DateOnly(2026, 1, 1);
            db.RegimeProfiles.AddRange(
                new RegimeProfile { Regime = Regime.Mrv, Version = 1, RuleVersion = "MRV-2026.1", MethodVersion = "EmissionCalculator-1.0", FactorSource = "AB 2023/2776 Ek I A.2", ValidFrom = profileStart, Approved = true, PreparedBy = "sistem-hazırlık", ApprovedBy = "sistem-onay" },
                new RegimeProfile { Regime = Regime.Ets, Version = 1, RuleVersion = "ETS-2026.1", MethodVersion = "EmissionCalculator-1.0", FactorSource = "AB 2003/87 Ek II C + 2023/2776", ValidFrom = profileStart, Approved = true, PreparedBy = "sistem-hazırlık", ApprovedBy = "sistem-onay" },
                new RegimeProfile { Regime = Regime.Dcs, Version = 1, RuleVersion = "DCS-2026.1", MethodVersion = "EmissionCalculator-1.0", FactorSource = "IMO MEPC.308(73) CF", ValidFrom = profileStart, Approved = true, PreparedBy = "sistem-hazırlık", ApprovedBy = "sistem-onay" });
            await db.SaveChangesAsync();
        }

        if (await db.Organizations.AnyAsync())
            return; // zaten tohumlanmış

        // --- Kurumlar (rol adları işlevsel; AK-02 açık karar) ---
        var company1 = new Organization { Type = OrganizationType.Sirket, Name = "Örnek Denizcilik A.Ş.", ImoCompanyNumber = "1000001", IsApproved = true };
        var company2 = new Organization { Type = OrganizationType.Sirket, Name = "Diğer Denizcilik A.Ş.", ImoCompanyNumber = "1000002", IsApproved = true };
        var verifier = new Organization { Type = OrganizationType.Dogrulayici, Name = "Örnek Doğrulama Kuruluşu", IsApproved = true };
        var authority = new Organization { Type = OrganizationType.YetkiliIdare, Name = "Yetkili İdare", IsApproved = true };
        var sysAdmin = new Organization { Type = OrganizationType.SistemYonetimi, Name = "Sistem İşletmecisi", IsApproved = true };
        db.Organizations.AddRange(company1, company2, verifier, authority, sysAdmin);

        // --- Gemiler ---
        var s1 = new Ship { Imo = "9308182", Name = "TURKON EGYPT", ShipType = "Konteyner gemisi", Flag = "Türkiye" };
        var s2 = new Ship { Imo = "9126742", Name = "ROZA A", ShipType = "Konteyner gemisi", Flag = "Türkiye" };
        var s3 = new Ship { Imo = "9127459", Name = "ALLEGRI", ShipType = "Konteyner gemisi", Flag = "Malta" };
        var s4 = new Ship { Imo = "9238064", Name = "DANIEL A", ShipType = "Konteyner gemisi", Flag = "Türkiye" };
        db.Ships.AddRange(s1, s2, s3, s4);

        var start = new DateOnly(2026, 1, 1);

        // --- Sorumluluk dönemleri: company1 → s1,s2,s3 ; company2 → s4 ---
        db.ResponsibilityPeriods.AddRange(
            new ResponsibilityPeriod { Ship = s1, Company = company1, StartDate = start },
            new ResponsibilityPeriod { Ship = s2, Company = company1, StartDate = start },
            new ResponsibilityPeriod { Ship = s3, Company = company1, StartDate = start },
            new ResponsibilityPeriod { Ship = s4, Company = company2, StartDate = start });

        // --- Doğrulayıcı yetkisi (akreditasyon durumu): verifier MRV ve ETS'te 'Yetkili' (DCS'te değil) ---
        db.VerifierAuthorizations.AddRange(
            new VerifierAuthorization { Verifier = verifier, Regime = Regime.Mrv, Status = VerifierAuthorizationStatus.Yetkili, StartDate = start },
            new VerifierAuthorization { Verifier = verifier, Regime = Regime.Ets, Status = VerifierAuthorizationStatus.Yetkili, StartDate = start });

        // --- Doğrulayıcı ataması: verifier YALNIZ s1,s2'ye atanmış (s3,s4 atama yok) ---
        db.VerifierAssignments.AddRange(
            new VerifierAssignment { Ship = s1, Verifier = verifier, Regime = Regime.Mrv, StartDate = start },
            new VerifierAssignment { Ship = s2, Verifier = verifier, Regime = Regime.Mrv, StartDate = start });

        await db.SaveChangesAsync();

        // --- Kullanıcılar (her kuruma bir kurum yöneticisi) ---
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        await CreateUser(userManager, "sirket", "sirket@mrv.local", "Şirket Yöneticisi", company1);
        await CreateUser(userManager, "digersirket", "digersirket@mrv.local", "Diğer Şirket Yöneticisi", company2);
        await CreateUser(userManager, "dogrulayici", "dogrulayici@mrv.local", "Doğrulayıcı Yöneticisi", verifier);
        await CreateUser(userManager, "idare", "idare@mrv.local", "İdare Yetkilisi", authority);
        await CreateUser(userManager, "sistem", "sistem@mrv.local", "Sistem İşletmecisi", sysAdmin);
    }

    private static async Task CreateUser(UserManager<ApplicationUser> userManager, string userName, string email, string fullName, Organization org)
    {
        var user = new ApplicationUser
        {
            UserName = userName,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            OrganizationId = org.Id,
            Role = OrgRole.KurumYoneticisi
        };
        await userManager.CreateAsync(user, DefaultPassword);
    }
}
