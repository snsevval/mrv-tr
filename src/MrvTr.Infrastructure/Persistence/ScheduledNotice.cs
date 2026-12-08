namespace MrvTr.Infrastructure.Persistence;

/// <summary>Zamanlanmış bir bildirimin gönderildiği kaydı (aynı hatırlatma ikinci kez gitmez). Anahtar ör. "er-deadline:{rapor}:7".</summary>
public class ScheduledNotice
{
    public string Key { get; set; } = "";
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
}
