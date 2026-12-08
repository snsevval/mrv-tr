using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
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

    public static async Task MigrateAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<MrvTrDbContext>();
        await db.Database.MigrateAsync();

        // --- Rejim profilleri (sürümlü kural kümesi; idempotent — kurumlar tohumlu olsa da ekle) ---
        if (!await db.RegimeProfiles.AnyAsync())
        {
            // v1: bugünkü mevzuat değerleri, AB MRV'nin başladığı 2018'den geçerli (önceki tarih için kural sürümü yoktur)
            var profileStart = new DateOnly(2018, 1, 1);
            var parameters = EmissionRules.Default.ToJson();
            db.RegimeProfiles.AddRange(
                new RegimeProfile { Regime = Regime.Mrv, Version = 1, RuleVersion = "MRV-2026.1", MethodVersion = "EmissionCalculator-1.0", FactorSource = "AB 2023/2776 Ek I A.2", ValidFrom = profileStart, Approved = true, Status = ProfileStatus.Approved, ParametersJson = parameters, PreparedBy = "sistem-hazırlık", ApprovedBy = "sistem-onay" },
                new RegimeProfile { Regime = Regime.Ets, Version = 1, RuleVersion = "ETS-2026.1", MethodVersion = "EmissionCalculator-1.0", FactorSource = "AB 2003/87 Ek II C + 2023/2776", ValidFrom = profileStart, Approved = true, Status = ProfileStatus.Approved, ParametersJson = parameters, PreparedBy = "sistem-hazırlık", ApprovedBy = "sistem-onay" },
                new RegimeProfile { Regime = Regime.Dcs, Version = 1, RuleVersion = "DCS-2026.1", MethodVersion = "EmissionCalculator-1.0", FactorSource = "IMO MEPC.308(73) CF", ValidFrom = profileStart, Approved = true, Status = ProfileStatus.Approved, ParametersJson = parameters, PreparedBy = "sistem-hazırlık", ApprovedBy = "sistem-onay" });
            await db.SaveChangesAsync();
        }

        // --- Liman sözlüğü (UN/LOCODE deniz limanları; başvuru verisi, her ortamda) ---
        await PortSeed.SeedAsync(db);
    }

    public static async Task BootstrapFirstCompanyAsync(IServiceProvider services, IConfigurationSection bootstrap)
    {
        var username = bootstrap["Username"]?.Trim();
        var email = bootstrap["Email"]?.Trim();
        var companyName = bootstrap["OrganizationName"]?.Trim();
        var password = bootstrap["Password"];
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(email) || string.IsNullOrEmpty(companyName)
            || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Bootstrap requires Username, Email, OrganizationName and Password.");
        if (username.Length > 256 || email.Length > 256 || companyName.Length > 200)
            throw new InvalidOperationException("An initial account field exceeds its maximum length.");
        if (password == DefaultPassword)
            throw new InvalidOperationException("Bootstrap requires a private administrator password.");

        var db = services.GetRequiredService<MrvTrDbContext>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var existing = await users.FindByNameAsync(username);
        if (existing is not null)
        {
            var company = await db.Organizations.FindAsync(existing.OrganizationId);
            if (existing.NormalizedEmail != users.NormalizeEmail(email) || existing.Role != OrgRole.KurumYoneticisi
                || company is not { Type: OrganizationType.Sirket, IsApproved: true } || company.Name != companyName)
                throw new InvalidOperationException("Bootstrap settings do not match the existing company administrator.");
            return;
        }

        if (await db.Organizations.AnyAsync() || await users.Users.AnyAsync())
            throw new InvalidOperationException("The initial company can only be provisioned in an empty database.");

        var organization = new Organization { Type = OrganizationType.Sirket, Name = companyName, IsApproved = true };
        db.Organizations.Add(organization);
        var result = await users.CreateAsync(new ApplicationUser
        {
            UserName = username,
            Email = email,
            EmailConfirmed = true,
            OrganizationId = organization.Id,
            Role = OrgRole.KurumYoneticisi
        }, password);
        if (!result.Succeeded)
            throw new InvalidOperationException("The initial company administrator could not be provisioned: "
                + string.Join(", ", result.Errors.Select(error => error.Code)));
        await transaction.CommitAsync();
    }

    public static async Task SeedAsync(IServiceProvider services)
    {
        await MigrateAsync(services);
        var db = services.GetRequiredService<MrvTrDbContext>();
        if (await db.Organizations.AnyAsync())
        {
            await DemoUserDetailsAsync(services);   // önceden tohumlanmış veritabanında da eksikler tamamlanır
            return; // zaten tohumlanmış
        }

        // --- Kurumlar (rol adları işlevsel; AK-02 açık karar) ---
        var company1 = new Organization { Type = OrganizationType.Sirket, Name = "Örnek Denizcilik A.Ş.", ImoCompanyNumber = "1000001", IsApproved = true };
        var company2 = new Organization { Type = OrganizationType.Sirket, Name = "Diğer Denizcilik A.Ş.", ImoCompanyNumber = "1000002", IsApproved = true };
        var verifier = new Organization { Type = OrganizationType.Dogrulayici, Name = "Örnek Doğrulama Kuruluşu", IsApproved = true,
            ImoCompanyNumber = "343", Address = "Rıhtım Caddesi 15, Karaköy", City = "İstanbul", Country = "Türkiye",
            PrincipalPlaceOfBusiness = "worldwide", Nab = "TÜRKAK", AccreditationNumber = "AB-0343-DOG" };
        var authority = new Organization { Type = OrganizationType.YetkiliIdare, Name = "Yetkili İdare", IsApproved = true };
        var sysAdmin = new Organization { Type = OrganizationType.SistemYonetimi, Name = "Sistem İşletmecisi", IsApproved = true };
        db.Organizations.AddRange(company1, company2, verifier, authority, sysAdmin);

        // --- Gemiler ---
        var s1 = new Ship { Imo = "9308182", Name = "TURKON EGYPT", ShipType = "Container ship", Flag = "Türkiye" };
        var s2 = new Ship { Imo = "9126742", Name = "ROZA A", ShipType = "Container ship", Flag = "Türkiye" };
        var s3 = new Ship { Imo = "9127459", Name = "ALLEGRI", ShipType = "Container ship", Flag = "Malta" };
        var s4 = new Ship { Imo = "9238064", Name = "DANIEL A", ShipType = "Container ship", Flag = "Türkiye" };
        db.Ships.AddRange(s1, s2, s3, s4);

        var start = new DateOnly(2026, 1, 1);

        // --- Sorumluluk dönemleri: company1 → s1,s2,s3 ; company2 → s4 ---
        // (THETIS: her yasal kapsam — MRV/ETS ve FuelEU — için ayrı dönem)
        foreach (var scope in LegalScopes.All)
            db.ResponsibilityPeriods.AddRange(
                new ResponsibilityPeriod { Ship = s1, Company = company1, StartDate = start, Scope = scope },
                new ResponsibilityPeriod { Ship = s2, Company = company1, StartDate = start, Scope = scope },
                new ResponsibilityPeriod { Ship = s3, Company = company1, StartDate = start, Scope = scope },
                new ResponsibilityPeriod { Ship = s4, Company = company2, StartDate = start, Scope = scope });

        // --- THETIS akreditasyon kaydı: sistem yöneticisi "Accredited" olarak onaylamış ---
        db.VerifierAccreditations.Add(new VerifierAccreditation
        {
            Verifier = verifier, Number = "AB-0343-DOG", Nab = "TÜRKAK", AccreditationDate = start, Status = AccreditationStatus.Accredited,
            IsActive = true, NotifiedAt = DateTime.UtcNow,
            Events = [new AccreditationStatusEvent { UserName = "Sistem Yöneticisi", Entity = "System Admin", Status = AccreditationStatus.Accredited }],
        });

        // --- Doğrulayıcı yetkisi (akreditasyon durumu): verifier MRV ve ETS'te 'Yetkili' (DCS'te değil) ---
        db.VerifierAuthorizations.AddRange(
            new VerifierAuthorization { Verifier = verifier, Regime = Regime.Mrv, Status = VerifierAuthorizationStatus.Yetkili, StartDate = start },
            new VerifierAuthorization { Verifier = verifier, Regime = Regime.Ets, Status = VerifierAuthorizationStatus.Yetkili, StartDate = start },
            new VerifierAuthorization { Verifier = verifier, Regime = Regime.FuelEu, Status = VerifierAuthorizationStatus.Yetkili, StartDate = start });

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
        await DemoUserDetailsAsync(services);
    }

    /// <summary>
    /// Demo kullanıcılarının iletişim bilgileri (Config › Users'ta telefon / adres / şehir / ülke zorunlu): boş kalırsa kullanıcı
    /// kendi kaydını (ör. e-posta bildirim aboneliğini) kaydedemez. Yalnız boş alanlar doldurulur.
    /// </summary>
    private static async Task DemoUserDetailsAsync(IServiceProvider services)
    {
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        foreach (var name in new[] { "sirket", "digersirket", "dogrulayici", "idare", "sistem" })
        {
            var user = await userManager.FindByNameAsync(name);
            if (user is null) continue;
            if (string.IsNullOrWhiteSpace(user.PhoneNumber)) { user.PhoneNumber = "+90 212 000 00 00"; await userManager.UpdateAsync(user); }
            var claims = await userManager.GetClaimsAsync(user);
            foreach (var (type, value) in new[] { ("mrv:address", "Rıhtım Caddesi 1"), ("mrv:city", "İstanbul"), ("mrv:country", "Türkiye") })
                if (!claims.Any(c => c.Type == type && !string.IsNullOrWhiteSpace(c.Value)))
                    await userManager.AddClaimAsync(user, new System.Security.Claims.Claim(type, value));
        }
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
