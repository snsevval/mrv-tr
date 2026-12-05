namespace MrvTr.Application.Common;

/// <summary>
/// Bir işlemin neden yapılamadığı — HTTP'den bağımsız. "409 döndür" değil "durum buna izin vermiyor" der;
/// bunun HTTP'de hangi koda karşılık geldiğine Api katmanı karar verir.
/// </summary>
public enum ErrorKind
{
    /// <summary>Kayıt yok ya da aktör onu göremez (varlığı sızdırılmaz).</summary>
    NotFound,
    /// <summary>Aktör kaydı görür ama bu işlemi yapmaya yetkisi yok.</summary>
    Forbidden,
    /// <summary>Kaydın şu anki durumu işleme izin vermiyor.</summary>
    Conflict,
    /// <summary>Girdi geçersiz ya da eksik.</summary>
    Invalid,
    /// <summary>İstek biçimsel olarak hatalı (ör. geçersiz bölüm anahtarı) — HTTP 400.</summary>
    BadRequest,
}

/// <param name="Recorded">Reddedilen deneme kaydın geçmişine yazıldı (denetim izi).</param>
/// <param name="Extra">Yanıta eklenecek ek alanlar (ör. yinelenen raporun kimliği: reportId).</param>
public sealed record Error(ErrorKind Kind, string? Message = null, bool Recorded = false, IReadOnlyDictionary<string, object?>? Extra = null)
{
    public static Error NotFound(string? message = null) => new(ErrorKind.NotFound, message);
    public static Error Forbidden(string? message = null) => new(ErrorKind.Forbidden, message);
    public static Error Conflict(string message) => new(ErrorKind.Conflict, message);
    public static Error Invalid(string message) => new(ErrorKind.Invalid, message);
    public static Error BadRequest(string message) => new(ErrorKind.BadRequest, message);
}

/// <summary>Ya değer ya hata. Servisler istisna fırlatmak yerine beklenen başarısızlıkları böyle döndürür.</summary>
public readonly struct Result<T>
{
    private readonly T? _value;

    private Result(T? value, Error? error) { _value = value; Error = error; }

    public Error? Error { get; }
    public bool IsSuccess => Error is null;
    public T Value => IsSuccess ? _value! : throw new InvalidOperationException($"Result is a failure: {Error}");

    public static implicit operator Result<T>(T value) => new(value, null);
    /// <summary>Açık başarı (T = object olduğunda örtük dönüşüm çalışmaz).</summary>
    public static Result<T> Success(T value) => new(value, null);
    public static implicit operator Result<T>(Error error) => new(default, error);
}
