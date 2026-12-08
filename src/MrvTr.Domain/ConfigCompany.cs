namespace MrvTr.Domain;

/// <summary>
/// THETIS Config › Companies: şirket hesabının (kayıtlı kurum) altında tanımlanan MRV şirketleri (ISM Company, Shipowner …).
/// "Company ID" (Ref) hesap içinde sıralıdır (101, 102 …); doğrulayıcı ortaklıkları bu Ref ile bağlanır (VerifierPartnership.CompanyRef).
/// </summary>
public class ConfigCompany
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Şirket hesabı (Organization.Type = Sirket).</summary>
    public Guid AccountId { get; set; }
    public Organization Account { get; set; } = null!;

    public string Ref { get; set; } = "";
    public string Nature { get; set; } = "";
    public string? Number { get; set; }
    public string Name { get; set; } = "";
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? Country { get; set; }
    public string? PrincipalPlaceOfBusiness { get; set; }
    public string? Registration { get; set; }
    /// <summary>Logo (data URL).</summary>
    public string? Logo { get; set; }
    /// <summary>Contact Person (name, title, jobTitle, address, phone, email) — JSON.</summary>
    public string? ContactJson { get; set; }

    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Sunucuda saklanan belge (Config › Companies › Documents, Config › Verifiers › Documents).
/// Sahibi: OwnerType ("company" | "verifier") + OwnerKey (şirket Ref'i / doğrulayıcı kurum Id'si); erişim OrgId (hesap) ile sınırlıdır.
/// </summary>
public class StoredDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrgId { get; set; }
    public string OwnerType { get; set; } = "";
    public string OwnerKey { get; set; } = "";
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "application/octet-stream";
    public long Size { get; set; }
    /// <summary>İçerik veritabanındaysa (Storage:Documents:Provider = Database); dış depodaysa null.</summary>
    public byte[]? Content { get; set; }
    /// <summary>Dış depodaki anahtar (FileSystem / S3); içerik veritabanındaysa null (KK-013).</summary>
    public string? StorageKey { get; set; }
    /// <summary>İçeriğin SHA-256 parmak izi (küçük harf onaltılık): okurken doğrulanır, değiştirilmiş belge fark edilir.</summary>
    public string? Sha256 { get; set; }
    public string UploadedBy { get; set; } = "";
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
