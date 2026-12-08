using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MrvTr.Application.Common;
using MrvTr.Application.Configuration;
using MrvTr.Application.Messaging;
using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Registration;

public sealed record RegisterCommand(string? Name, string? Email, string? RetypeEmail, string? RegisteringAs, string? Telephone,
    string? Address, string? City, string? Country, bool NotRobot = false, string? Website = null);

/// <summary>Başvuru kaydedildi: etkinleştirme bağlantısının gizli belirteci (yalnız e-postada), kişi ve rolü.</summary>
public sealed record RegistrationCreated(string Token, string Email, OrganizationType Role);

public sealed record ActivateCommand(string? Token, string? Username, string? Password, string? RetypePassword);

/// <summary>Hesap etkinleşti. <c>AdministratorEmails</c>: bayrak devleti başvurusunda haber verilecek sistem yöneticileri.</summary>
public sealed record AccountActivated(string Name, string Email, string Country, OrganizationType Role, string Username,
    IReadOnlyList<string> AdministratorEmails);

/// <summary>
/// THETIS kayıt akışının iş kuralları (V01 Registration): başvuru (zorunlu alanlar, robot onayı, e-posta ve telefon biçimi, ülke başına
/// tek bayrak devleti, ulusal idarenin ülkesi için bayrak devleti açılmaz), etkinleştirme (24 saat geçerli belirteç, kurum + kurum
/// yöneticisi kullanıcı tek işlemde; bayrak devleti sistem yöneticisi onaylayana kadar kapalı). E-posta metinleri, bağlantı adresi ve istek
/// sınırı Api'de kalır (oturum ve istek adresine bağlı).
/// </summary>
public sealed class RegistrationService(MrvTrDbContext db, UserManager<ApplicationUser> userManager, IConfiguration config, MessageBoard board)
{
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static OrganizationType? ParseRole(string? v) => v switch
    {
        "Company" => OrganizationType.Sirket,
        "Verifier" => OrganizationType.Dogrulayici,
        "Flag State" => OrganizationType.YetkiliIdare,
        _ => null,
    };

    public async Task<Result<RegistrationCreated>> RegisterAsync(RegisterCommand req, CancellationToken token)
    {
        // gizli bal küpü alanı (otomatik doldurulursa reddedilir)
        if (!string.IsNullOrEmpty(req.Website)) return Error.Invalid("Please confirm that you are not a robot.");

        static string T(string? v) => (v ?? "").Trim();
        var missing = new List<string>();
        if (T(req.Name) == "") missing.Add("Name");
        if (T(req.Email) == "") missing.Add("Email");
        if (T(req.RetypeEmail) == "") missing.Add("Retype email");
        var role = ParseRole(req.RegisteringAs);
        if (role is null) missing.Add("Registering as");
        if (T(req.Telephone) == "") missing.Add("Telephone");
        if (T(req.Address) == "") missing.Add("Address");
        if (T(req.City) == "") missing.Add("City");
        if (T(req.Country) == "") missing.Add("Country");
        // H3: boş formda önce eksik alanlar listelenir; robot onayı sonra istenir
        if (missing.Count > 0) return Error.Invalid($"Please fill in the mandatory fields: {string.Join(", ", missing)}.");
        if (!req.NotRobot) return Error.Invalid("Please confirm that you are not a robot.");
        // H8: telefon yalnız rakam, boşluk, +, -, ( ) içerir (en fazla 40 karakter)
        if (!System.Text.RegularExpressions.Regex.IsMatch(T(req.Telephone), @"^\+?[0-9 ()\-]{1,40}$"))
            return Error.Invalid("Please enter a valid telephone number (digits, spaces, +, - and brackets only).");

        var email = T(req.Email);
        if (!MailAddress.TryCreate(email, out _) || email.Length > 256) return Error.Invalid("Please enter a valid email address.");
        if (!string.Equals(email, T(req.RetypeEmail), StringComparison.OrdinalIgnoreCase)) return Error.Invalid("The email addresses do not match.");
        if (T(req.Name).Length > 200 || T(req.Telephone).Length > 40 || T(req.Address).Length > 500 || T(req.City).Length > 200 || T(req.Country).Length > 100)
            return Error.Invalid("One or more fields are too long.");
        if (await userManager.FindByEmailAsync(email) is not null) return Error.Conflict("A user account with this email already exists.");

        // THETIS: her ülke için yalnız bir kayıtlı (self register) Flag State kullanıcısı; diğerlerini o kullanıcı oluşturur
        var country = T(req.Country);
        var now = DateTime.UtcNow;
        // H45: ulusal Yetkili İdarenin ülkesi (MRV-TR'de Türkiye) için ayrıca Bayrak Devleti hesabı açılmaz; o bayrağın gemilerini idare izler
        var authorityCountry = config["App:AuthorityCountry"] ?? "Türkiye";
        if (role == OrganizationType.YetkiliIdare && string.Equals(country, authorityCountry, StringComparison.OrdinalIgnoreCase))
            return Error.Conflict($"Ships flying the flag of {country} are overseen by the national Administering Authority. A Flag State account cannot be registered for {country}.");
        // H45: kayıtlı hesap kadar, başka e-postayla açılmış ve süresi dolmamış BEKLEYEN başvuru da ülkeyi tutar
        if (role == OrganizationType.YetkiliIdare && (await db.Organizations.AnyAsync(o => o.Type == OrganizationType.YetkiliIdare && o.Country == country, token)
                || await db.UserRegistrations.AnyAsync(r => r.RegisteringAs == OrganizationType.YetkiliIdare && r.Country == country
                    && r.ActivatedAt == null && r.ExpiresAt > now && r.Email != email, token)))
            return Error.Conflict($"A Flag State account for {country} is already registered. Only one self registered account is allowed per country; please contact your country's self registered user to create an account for you.");

        var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        // aynı e-postanın bekleyen eski kayıtları geçersiz olur
        foreach (var o in await db.UserRegistrations.Where(r => r.Email == email && r.ActivatedAt == null).ToListAsync(token)) o.ExpiresAt = now;
        db.UserRegistrations.Add(new UserRegistration
        {
            Name = T(req.Name), Email = email, RegisteringAs = role!.Value, Telephone = T(req.Telephone),
            Address = T(req.Address), City = T(req.City), Country = country, TokenHash = Hash(raw),
        });
        await db.SaveChangesAsync(token);
        return new RegistrationCreated(raw, email, role.Value);
    }

    /// <summary>Etkinleştirme bağlantısının sahibi (bağlantı geçersiz ya da süresi dolmuşsa bulunamadı).</summary>
    public async Task<Result<string>> PendingNameAsync(string token, CancellationToken ct) =>
        await PendingAsync(token, ct) is { } reg ? reg.Name : Error.NotFound("This activation link is invalid or has expired.");

    public async Task<Result<AccountActivated>> ActivateAsync(ActivateCommand req, CancellationToken ct)
    {
        var reg = await PendingAsync(req.Token ?? "", ct);
        if (reg is null) return Error.NotFound("This activation link is invalid or has expired.");
        var username = (req.Username ?? "").Trim();
        if (username.Length is < 3 or > 50) return Error.Invalid("Username must be between 3 and 50 characters.");
        if (string.IsNullOrEmpty(req.Password) || req.Password != req.RetypePassword) return Error.Invalid("The passwords do not match.");
        if (await userManager.FindByNameAsync(username) is not null) return Error.Conflict("This username is already taken.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // H45: etkinleştirme anında da ülke başına tek bayrak devleti (aynı anda açılmış iki başvuru ikisi de etkinleşemez)
        if (reg.RegisteringAs == OrganizationType.YetkiliIdare
            && await db.Organizations.AnyAsync(o => o.Type == OrganizationType.YetkiliIdare && o.Country == reg.Country, ct))
            return Error.Conflict($"A Flag State account for {reg.Country} is already registered. Only one self registered account is allowed per country.");
        var org = new Organization
        {
            Type = reg.RegisteringAs, Name = reg.Name, Address = reg.Address, City = reg.City, Country = reg.Country,
            // kurum bilgileri (şirket / doğrulayıcı / akreditasyon) ayrıca kaydedilir;
            // Flag State: sistem yöneticisi yasal yetkiyi onaylayana kadar giriş yapılamaz
            IsApproved = false,
        };
        db.Organizations.Add(org);
        await db.SaveChangesAsync(ct);

        var user = new ApplicationUser
        {
            UserName = username, Email = reg.Email, EmailConfirmed = true, FullName = reg.Name, PhoneNumber = reg.Telephone,
            OrganizationId = org.Id, Role = OrgRole.KurumYoneticisi,
        };
        var created = await userManager.CreateAsync(user, req.Password);
        if (!created.Succeeded) return Error.Invalid(string.Join(" ", created.Errors.Select(e => e.Description)));
        await userManager.AddClaimsAsync(user, [
            new System.Security.Claims.Claim(ConfigService.ClaimPrefix + "address", reg.Address),
            new System.Security.Claims.Claim(ConfigService.ClaimPrefix + "city", reg.City),
            new System.Security.Claims.Claim(ConfigService.ClaimPrefix + "country", reg.Country),
        ]);
        reg.ActivatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        // H47: yeni bayrak devleti başvurusu sistem yöneticisine bildirilir (yasal yetki onayı bekliyor)
        IReadOnlyList<string> admins = [];
        if (reg.RegisteringAs == OrganizationType.YetkiliIdare)
        {
            var adminUsers = db.Users.Where(u => db.Organizations.Any(o => o.Id == u.OrganizationId && o.Type == OrganizationType.SistemYonetimi));
            admins = await adminUsers.Where(u => u.Email != null).Select(u => u.Email!).ToListAsync(ct);
            await board.ToUsersAsync(await adminUsers.Select(u => u.Id).ToListAsync(ct), MessageLevel.Warning,
                $"New Flag State account pending confirmation: {reg.Name} ({reg.Country}).", "#private/flagstates");
        }
        return new AccountActivated(reg.Name, reg.Email, reg.Country, reg.RegisteringAs, username, admins);
    }

    private Task<UserRegistration?> PendingAsync(string token, CancellationToken ct)
    {
        var hash = Hash(token);
        var now = DateTime.UtcNow;
        return db.UserRegistrations.FirstOrDefaultAsync(r => r.TokenHash == hash && r.ActivatedAt == null && r.ExpiresAt > now, ct);
    }
}
