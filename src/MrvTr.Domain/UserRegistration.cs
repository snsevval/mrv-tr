namespace MrvTr.Domain;

/// <summary>
/// THETIS "User registration form" ile oluşturulan bekleyen kayıt. E-postadaki aktivasyon bağlantısı
/// 24 saat geçerlidir; kullanıcı adı + parola belirlenince kurum ve kullanıcı oluşturulur.
/// Belirtecin yalnız SHA-256 özeti saklanır.
/// </summary>
public class UserRegistration
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    /// <summary>Registering as: Company → Sirket, Verifier → Dogrulayici, Flag State → YetkiliIdare.</summary>
    public OrganizationType RegisteringAs { get; set; }
    public string Telephone { get; set; } = "";
    public string Address { get; set; } = "";
    public string City { get; set; } = "";
    public string Country { get; set; } = "";

    public string TokenHash { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddHours(24);
    public DateTime? ActivatedAt { get; set; }
}
