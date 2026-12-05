using Microsoft.AspNetCore.Mvc;
using MrvTr.Application.Common;

namespace MrvTr.Api.Hosting;

/// <summary>
/// Servis katmanının sonucunu HTTP yanıtına çevirir — "garson" ile "mutfak" arasındaki tek köprü.
/// Yanıt biçimi arayüzün beklediğiyle aynıdır: { message } ya da reddedilen deneme kaydedildiyse { message, recorded: true }.
/// </summary>
public static class ResultHttp
{
    public static IActionResult ToHttp(this Error error, ControllerBase c)
    {
        object? body = error.Message is null ? null
            : error.Recorded ? new { message = error.Message, recorded = true } : new { message = error.Message };
        return (error.Kind, body) switch
        {
            (ErrorKind.NotFound, null) => c.NotFound(),
            (ErrorKind.NotFound, _) => c.NotFound(body),
            (ErrorKind.Forbidden, null) => c.Forbid(),
            (ErrorKind.Forbidden, _) => c.StatusCode(StatusCodes.Status403Forbidden, body),
            (ErrorKind.Conflict, _) => c.StatusCode(StatusCodes.Status409Conflict, body),
            (ErrorKind.Invalid, _) => c.StatusCode(StatusCodes.Status422UnprocessableEntity, body),
            _ => throw new ArgumentOutOfRangeException(nameof(error), error.Kind, null),
        };
    }

    /// <summary>Başarıda <paramref name="ok"/> ile yanıt üretir, başarısızlıkta hatayı çevirir.</summary>
    public static async Task<IActionResult> ToHttpAsync<T>(this Result<T> result, ControllerBase c, Func<T, Task<IActionResult>> ok) =>
        result.IsSuccess ? await ok(result.Value) : result.Error!.ToHttp(c);
}
