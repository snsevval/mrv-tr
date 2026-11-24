using Microsoft.AspNetCore.Identity;

namespace MrvTr.Infrastructure.Identity;

/// <summary>
/// Sistem kullanıcısı. Bir kuruma (Şirket/Doğrulayıcı/Yetkili idare/Sistem yönetimi) ve
/// kurum içi role (yönetici/hazırlayıcı/onaylayıcı/salt okuyucu) bağlanır — rapor Tablo 40.
/// Kurum/üyelik/rol ilişkileri M1 milestone'unda domain varlıklarıyla eklenecek.
/// </summary>
public class ApplicationUser : IdentityUser
{
    public string? FullName { get; set; }
}
