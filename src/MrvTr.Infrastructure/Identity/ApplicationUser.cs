using Microsoft.AspNetCore.Identity;
using MrvTr.Domain;

namespace MrvTr.Infrastructure.Identity;

/// <summary>
/// Sistem kullanıcısı. Bir kuruma (Şirket/Doğrulayıcı/Yetkili idare/Sistem yönetimi) ve
/// kurum içi bir role (yönetici/hazırlayıcı/onaylayıcı/salt okuyucu) bağlıdır — rapor Tablo 40.
/// Kullanıcının çalışma alanı = bağlı olduğu kurumun türü.
/// </summary>
public class ApplicationUser : IdentityUser
{
    public string? FullName { get; set; }

    public Guid OrganizationId { get; set; }
    public Organization? Organization { get; set; }

    public OrgRole Role { get; set; }
}
