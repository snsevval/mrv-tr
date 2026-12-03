namespace MrvTr.Domain;

/// <summary>
/// H50: sistem yöneticisinin kullanıcı hesabı üzerindeki işlemleri (askıya alma, yeniden etkinleştirme, kilit açma,
/// parola sıfırlama e-postası). Yalnız eklenir, değiştirilmez: kim, ne zaman, neden.
/// </summary>
public class AccountEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "";
    public DateTime At { get; set; } = DateTime.UtcNow;
    /// <summary>Suspended / Reactivated / Unlocked / PasswordResetSent</summary>
    public string Action { get; set; } = "";
    public string ByUserName { get; set; } = "";
    public string? Reason { get; set; }
}

public enum MessageLevel { Info = 1, Warning = 2, Error = 3 }

/// <summary>
/// H19 / H67: kullanıcının mesaj panosu (Message Boards). Sistem olayları (rapor / plan durumu, ortaklık, akreditasyon,
/// hesap) ve sistem yöneticisi duyuruları kullanıcıya ayrı ayrı yazılır; kullanıcı kapattığında (DismissedAt) panodan
/// düşer ama uyarı geçmişinde (Alert history) kalır.
/// </summary>
public class UserMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "";
    public MessageLevel Level { get; set; } = MessageLevel.Info;
    public string Text { get; set; } = "";
    /// <summary>İlgili ekran (ör. #private/ereports/{id}); yoksa null.</summary>
    public string? Link { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? DismissedAt { get; set; }
    /// <summary>Sistem yöneticisi duyurusundan geldiyse duyurunun kimliği.</summary>
    public Guid? AnnouncementId { get; set; }
}

/// <summary>Sistem yöneticisinin yayımladığı duyuru (ör. planlı bakım); hedef kitlenin her kullanıcısına mesaj olarak düşer.</summary>
public class Announcement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public MessageLevel Level { get; set; } = MessageLevel.Info;
    public string Text { get; set; } = "";
    /// <summary>All / Sirket / Dogrulayici / YetkiliIdare</summary>
    public string Audience { get; set; } = "All";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string ByUserName { get; set; } = "";
    public int Recipients { get; set; }
}
