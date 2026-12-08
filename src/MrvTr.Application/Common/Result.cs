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
    /// <summary>Dış hizmet (ör. e-posta sunucusu) şu an kullanılamıyor — HTTP 503.</summary>
    Unavailable,
}

/// <param name="Recorded">Reddedilen deneme kaydın geçmişine yazıldı (denetim izi).</param>
/// <param name="Extra">Yanıta eklenecek ek alanlar (ör. yinelenen raporun kimliği: reportId).</param>
/// <param name="Code">
/// Sabit, makinece okunur hata kodu (ör. <c>report_locked</c>); verilmezse türün genel kodu (<see cref="ErrorCodes.For(ErrorKind)"/>).
/// Mesaj değişebilir, kod değişmez: istemci kararını koda göre verir.
/// </param>
public sealed record Error(ErrorKind Kind, string? Message = null, bool Recorded = false, IReadOnlyDictionary<string, object?>? Extra = null,
    string? Code = null)
{
    public static Error NotFound(string? message = null, string? code = null) => new(ErrorKind.NotFound, message, Code: code);
    public static Error Forbidden(string? message = null, string? code = null) => new(ErrorKind.Forbidden, message, Code: code);
    public static Error Conflict(string message, string? code = null) => new(ErrorKind.Conflict, message, Code: code);
    public static Error Invalid(string message, string? code = null) => new(ErrorKind.Invalid, message, Code: code);
    public static Error BadRequest(string message, string? code = null) => new(ErrorKind.BadRequest, message, Code: code);
    public static Error Unavailable(string message, string? code = null) => new(ErrorKind.Unavailable, message, Code: code);

    /// <summary>Yanıttaki kod: verilen özel kod ya da türün genel kodu.</summary>
    public string ResolvedCode => Code ?? ErrorCodes.For(Kind);
}

/// <summary>
/// Hata yanıtlarındaki sabit kodlar (<c>{ "message": …, "code": … }</c>). Genel kodlar HTTP durumuna karşılık gelir; özel kodlar
/// istemcinin ayrıca tepki verebileceği durumlar içindir.
/// </summary>
public static class ErrorCodes
{
    // genel
    public const string BadRequest = "bad_request";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not_found";
    public const string Conflict = "conflict";
    public const string Invalid = "invalid";
    public const string RateLimited = "rate_limited";
    public const string Unavailable = "unavailable";
    public const string ServerError = "server_error";
    // özel
    /// <summary>Kayıt bu arada başkası tarafından değiştirildi (eşzamanlı düzenleme).</summary>
    public const string StaleVersion = "stale_version";
    /// <summary>Rapor ya da plan bu durumda değiştirilemez (sunulmuş / kilitli).</summary>
    public const string RecordLocked = "record_locked";
    /// <summary>Aynı gemi, rejim ve dönem için rapor zaten var (<c>reportId</c> alanında).</summary>
    public const string DuplicateReport = "duplicate_report";
    /// <summary>Faaliyetin tarihinde yürürlükte onaylı kural sürümü (rejim profili) yok; hesap yapılmadı.</summary>
    public const string RuleVersionMissing = "rule_version_missing";
    /// <summary>İşlem onaylayıcı ya da kurum yöneticisi ister; kullanıcı hazırlayıcı.</summary>
    public const string ApproverRequired = "approver_required";

    public static string For(ErrorKind kind) => kind switch
    {
        ErrorKind.NotFound => NotFound,
        ErrorKind.Forbidden => Forbidden,
        ErrorKind.Conflict => Conflict,
        ErrorKind.Invalid => Invalid,
        ErrorKind.BadRequest => BadRequest,
        ErrorKind.Unavailable => Unavailable,
        _ => "error",
    };

    /// <summary>Kodu verilmemiş hata yanıtı için HTTP durumuna göre genel kod.</summary>
    public static string ForStatus(int status) => status switch
    {
        400 => BadRequest,
        401 => Unauthorized,
        403 => Forbidden,
        404 => NotFound,
        405 => "method_not_allowed",
        409 => Conflict,
        412 => StaleVersion,
        413 => "too_large",
        415 => "unsupported_media_type",
        422 => Invalid,
        428 => "precondition_required",
        429 => RateLimited,
        499 => "cancelled",
        503 => Unavailable,
        >= 500 => ServerError,
        _ => "error",
    };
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

/// <summary>Yeni bir kayıt oluştu: nerede bulunduğu ve yanıt gövdesi (Api: 201 Created).</summary>
public sealed record CreatedAt(string Location, object Body);

/// <summary>İşlem başarılı, döndürülecek içerik yok (Api: 204 No Content).</summary>
public sealed record Nothing
{
    public static readonly Nothing Value = new();
}

/// <summary>Yüklenen dosya (HTTP'den bağımsız): ad, tür, boyut ve içeriği okuyan akış.</summary>
public sealed record IncomingFile(string FileName, string? ContentType, long Length, Func<Stream> OpenReadStream);

/// <summary>İndirilecek dosya (Api: dosya yanıtı).</summary>
public sealed record FileDownload(byte[] Content, string ContentType, string FileName);
