using Microsoft.AspNetCore.Mvc;
using MrvTr.Application.Common;

namespace MrvTr.Api.Hosting;

/// <summary>
/// Servis katmanının sonucunu HTTP yanıtına çevirir — "garson" ile "mutfak" arasındaki tek köprü.
/// Yanıt biçimi: { message, code } (mesajı olmayan hatada yalnız code); reddedilen deneme kaydedildiyse recorded: true.
/// </summary>
public static class ResultHttp
{
    public static IActionResult ToHttp(this Error error, ControllerBase c)
    {
        // { message, code } — mesajı olmayan hatada yalnız kod; reddedilen deneme kaydedildiyse recorded, ek alanlar (ör. reportId)
        var body = new Dictionary<string, object?>();
        if (error.Message is not null) body["message"] = error.Message;
        body["code"] = error.ResolvedCode;
        if (error.Recorded) body["recorded"] = true;
        foreach (var (key, value) in error.Extra ?? new Dictionary<string, object?>()) body[key] = value;
        return (error.Kind, body) switch
        {
            (ErrorKind.NotFound, _) => c.NotFound(body),
            (ErrorKind.Forbidden, _) => c.StatusCode(StatusCodes.Status403Forbidden, body),
            (ErrorKind.Conflict, _) => c.StatusCode(StatusCodes.Status409Conflict, body),
            (ErrorKind.Invalid, _) => c.StatusCode(StatusCodes.Status422UnprocessableEntity, body),
            (ErrorKind.BadRequest, _) => c.BadRequest(body),
            (ErrorKind.Unavailable, _) => c.StatusCode(StatusCodes.Status503ServiceUnavailable, body),
            _ => throw new ArgumentOutOfRangeException(nameof(error), error.Kind, null),
        };
    }

    /// <summary>Genel sonuç: CreatedAt → 201, Nothing → 204, diğer değer → 200.</summary>
    public static IActionResult ToHttp(this Result<object> result, ControllerBase c) => !result.IsSuccess ? result.Error!.ToHttp(c) : result.Value switch
    {
        CreatedAt created => c.Created(created.Location, created.Body),
        Nothing => c.NoContent(),
        FileDownload file => c.File(file.Content, file.ContentType, file.FileName),
        var value => c.Ok(value),
    };

    /// <summary>Başarıda <paramref name="ok"/> ile yanıt üretir, başarısızlıkta hatayı çevirir.</summary>
    public static async Task<IActionResult> ToHttpAsync<T>(this Result<T> result, ControllerBase c, Func<T, Task<IActionResult>> ok) =>
        result.IsSuccess ? await ok(result.Value) : result.Error!.ToHttp(c);

    /// <summary>
    /// Tipli okuma: kullanıcıyı çözer, servisi çağırır, başarıda 200 + <typeparamref name="T"/>. Eylem
    /// <c>ActionResult&lt;T&gt;</c> döndürdüğü için API sözleşmesindeki yanıt şeması koddan çıkarılır (KK-012).
    /// </summary>
    public static async Task<ActionResult<T>> Typed<T>(this ControllerBase c, MrvTr.Api.Services.ActorResolver actors,
        Func<Actor, Task<Result<T>>> action)
    {
        var (actor, error) = await actors.ResolveAsync(c.User, c);
        if (error is not null) return (ActionResult)error;
        var result = await action(actor!);
        return result.IsSuccess ? c.Ok(result.Value) : (ActionResult)result.Error!.ToHttp(c);
    }
}
