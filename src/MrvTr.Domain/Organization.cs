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

    // --- Kurum künyesi (THETIS Verifier for MRV/ETS: Number, Address, City, Country, Principal place of business, NAB, Accreditation Number) ---
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? Country { get; set; }
    public string? PrincipalPlaceOfBusiness { get; set; }
    /// <summary>Doğrulayıcı: ulusal akreditasyon kuruluşu (NAB).</summary>
    public string? Nab { get; set; }
    /// <summary>Doğrulayıcı: akreditasyon numarası.</summary>
    public string? AccreditationNumber { get; set; }

    /// <summary>
    /// THETIS Config > Verifiers: bir doğrulayıcı hesabı (kayıtla açılan kurum) birden fazla doğrulayıcı kurumu tanımlayabilir.
    /// Eklenen her doğrulayıcı kurumu, hesabın kurumuna bağlı ayrı bir Organization'dır; hesabın kullanıcıları
    /// bu kurumların atamalarına / ortaklıklarına erişir.
    /// </summary>
    public Guid? ParentOrganizationId { get; set; }
    public Organization? ParentOrganization { get; set; }

    /// <summary>Doğrulayıcı logosu (THETIS "Upload verifier logo"; üretilen belgelerde kullanılır) — data:image/... URL.</summary>
    public string? Logo { get; set; }

    /// <summary>Sistem yönetimi onayı — onaylanmamış kurum iş işlemi yapamaz (rapor YG-001/002).</summary>
    public bool IsApproved { get; set; }
}
