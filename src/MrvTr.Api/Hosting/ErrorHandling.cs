using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using MrvTr.Application.Common;
using Serilog.Context;

namespace MrvTr.Api.Hosting;

/// <summary>
/// Merkezi hata yönetimi ve istek takip numarası.
///
/// - Her isteğe kısa bir takip numarası verilir (X-Request-Id). Önde bir ters vekil sunucu geçerli bir numara
///   gönderiyorsa o kullanılır; böylece aynı istek vekil sunucunun ve uygulamanın loglarında aynı numarayla görünür.
/// - Numara isteğin bütün log satırlarına eklenir: kullanıcı "hata aldım, kod 7f3a…" dediğinde ilgili loglar bulunur.
/// - Beklenmeyen bir hata, iç ayrıntı sızdırmadan tek biçimde döner (RFC 9457 ProblemDetails):
///   { "message": "...", "requestId": "..." } — arayüz zaten "message" alanını gösterir.
/// - Her hata yanıtında sabit bir kod vardır ("code": not_found, invalid, stale_version, …; <see cref="ErrorCodes"/>): servis
///   hatalarında servisin verdiği, controller'ın kendi döndürdüğü hatalarda ve gövdesiz hatalarda HTTP durumunun genel kodu.
/// </summary>
public static partial class ErrorHandling
{
    public const string RequestIdHeader = "X-Request-Id";
    public const string UnexpectedErrorMessage = "An unexpected error occurred. Please try again later.";

    [GeneratedRegex("^[A-Za-z0-9._-]{1,64}$")]
    private static partial Regex ValidRequestId();

    public static IServiceCollection AddErrorHandling(this IServiceCollection services) =>
        services.Configure<MvcOptions>(o => o.Filters.Add<ErrorCodeFilter>())
        .AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
        {
            ctx.ProblemDetails.Extensions["requestId"] = ctx.HttpContext.TraceIdentifier;
            ctx.ProblemDetails.Extensions["code"] = ErrorCodes.ForStatus(ctx.ProblemDetails.Status ?? ctx.HttpContext.Response.StatusCode);
            // Yalnız sunucu hatalarında genel mesaj; 4xx'lerde controller kendi mesajını verir
            if (ctx.ProblemDetails.Status >= 500)
            {
                ctx.ProblemDetails.Title = UnexpectedErrorMessage;
                ctx.ProblemDetails.Detail = null;
                ctx.ProblemDetails.Extensions["message"] = UnexpectedErrorMessage;
            }
        });

    /// <summary>Boru hattının en başında: takip numarası + loglara ekleme + beklenmeyen hataları yakalama.</summary>
    public static WebApplication UseErrorHandling(this WebApplication app)
    {
        app.Use(async (ctx, next) =>
        {
            var incoming = ctx.Request.Headers[RequestIdHeader].ToString();
            ctx.TraceIdentifier = ValidRequestId().IsMatch(incoming) ? incoming : Guid.NewGuid().ToString("N")[..12];
            // Yanıt gönderilmeden hemen önce eklenir: hata yakalayıcı hatalı yanıtı yeniden yazarken başlıkları temizler
            ctx.Response.OnStarting(() => { ctx.Response.Headers[RequestIdHeader] = ctx.TraceIdentifier; return Task.CompletedTask; });
            using (LogContext.PushProperty("RequestId", ctx.TraceIdentifier))
                await next();
        });
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            // İstek iptal edildiyse (kullanıcı sayfadan ayrıldı) bu bir sunucu hatası değildir
            StatusCodeSelector = ex => ex is OperationCanceledException ? 499 : StatusCodes.Status500InternalServerError,
        });
        // gövdesiz API hata yanıtı (ör. oturumsuz 401, yetkisiz 403, bilinmeyen adres 404): yalnız sabit kod
        app.UseStatusCodePages(async ctx =>
        {
            var http = ctx.HttpContext;
            if (!http.Request.Path.StartsWithSegments("/api")) return;
            await http.Response.WriteAsJsonAsync(new { code = ErrorCodes.ForStatus(http.Response.StatusCode) });
        });
        return app;
    }

    /// <summary>
    /// Controller'ın doğrudan döndürdüğü hata gövdesine (ör. <c>UnprocessableEntity(new { message })</c>) kod eklenir; servis
    /// hatalarında kod zaten vardır (<see cref="ResultHttp"/>), ASP.NET'in doğrulama yanıtında (ProblemDetails) ek alan olarak.
    /// </summary>
    public sealed class ErrorCodeFilter(IOptions<JsonOptions> mvc) : IAlwaysRunResultFilter
    {
        public void OnResultExecuting(ResultExecutingContext context)
        {
            if (context.Result is not ObjectResult { Value: not null } result) return;
            var status = result.StatusCode ?? 200;
            if (status < 400) return;
            var code = ErrorCodes.ForStatus(status);
            switch (result.Value)
            {
                case ProblemDetails problem:
                    problem.Extensions.TryAdd("code", code);
                    return;
                case IDictionary<string, object?> fields:
                    fields.TryAdd("code", code);
                    return;
                case string:
                    return;
            }
            var element = JsonSerializer.SerializeToElement(result.Value, mvc.Value.JsonSerializerOptions);
            if (element.ValueKind != JsonValueKind.Object || element.TryGetProperty("code", out _)) return;
            var body = new Dictionary<string, object?>();
            foreach (var property in element.EnumerateObject()) body[property.Name] = property.Value.Clone();
            body["code"] = code;
            result.Value = body;
            result.DeclaredType = null;
        }

        public void OnResultExecuted(ResultExecutedContext context) { }
    }
}
