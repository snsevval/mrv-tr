namespace MrvTr.Domain;

/// <summary>
/// Takvim günü Türkiye saatine göredir (2016'dan beri yıl boyu UTC+3). Sunucu UTC çalıştığı için
/// "bugün" UTC'den alınırsa 00:00–03:00 arasında bir önceki gün sayılır.
/// </summary>
public static class TurkeyTime
{
    public static DateOnly Today => DateOf(DateTime.UtcNow);
    public static DateOnly DateOf(DateTime utc) => DateOnly.FromDateTime(utc.AddHours(3));
}
