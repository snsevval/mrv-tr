using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;

namespace MrvTr.Application.Common;

/// <summary>
/// İşlemi kim yapıyor: kullanıcı, kurumu ve (bayrak devleti hesabıysa) görebildiği bayraklar.
///
/// Servis katmanı kullanıcının nereden geldiğini bilmez: tarayıcıdaki oturum, XML içe aktarım ya da ileride
/// kullanıcı adına çalışan bir yapay zekâ ajanı aynı Actor ile gelir ve AYNI yetki kurallarına tabi olur.
/// Bir ajan, adına çalıştığı kullanıcının yapamayacağı hiçbir şeyi yapamaz.
/// </summary>
public sealed record Actor(ApplicationUser User, Organization Organization, string[]? FlagScope = null)
{
    public string UserId => User.Id;
    public OrganizationType OrganizationType => Organization.Type;
    /// <summary>Salt okuyucu rolü hiçbir kaydı değiştiremez.</summary>
    public bool IsReadOnly => User.Role == OrgRole.SaltOkuyucu;
}
