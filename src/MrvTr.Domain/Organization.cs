namespace MrvTr.Domain;

/// <summary>
/// Kurum: Şirket / Doğrulayıcı / Yetkili idare / Sistem yönetimi (rapor Şekil 23, Tablo 69).
/// Kullanıcılar bir kuruma bağlıdır; kurumun türü kullanıcının çalışma alanını belirler.
/// </summary>
public class Organization
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public OrganizationType Type { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Şirketler için IMO şirket numarası (rapor FG-02).</summary>
    public string? ImoCompanyNumber { get; set; }

    /// <summary>Sistem yönetimi onayı — onaylanmamış kurum iş işlemi yapamaz (rapor YG-001/002).</summary>
    public bool IsApproved { get; set; }
}
