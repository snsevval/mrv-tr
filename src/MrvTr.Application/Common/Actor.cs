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
    /// <summary>
    /// Onaylayabilir mi (rapor Tablo 40–41: kurum içi roller): belgeyi bir sonraki aşamaya taşıyan bağlayıcı işlemleri (gönderme, idareye
    /// sunma, revizyon açma, doğrulama sonucu, idari karar, ICB) yalnız onaylayıcı ya da kurum yöneticisi yapar; hazırlayıcı veriyi ve
    /// taslakları hazırlar.
    /// </summary>
    public bool CanApprove => User.Role is OrgRole.KurumYoneticisi or OrgRole.Onaylayici;

    /// <summary>Hazırlayıcı onaylayıcı işlemi denediğinde dönen açıklama.</summary>
    public const string ApproverRequiredMessage =
        "Only an approver or the administrator of your organisation can take this step. Preparers can prepare the data and the drafts.";
}
