using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi;

namespace MrvTr.Api.Hosting;

/// <summary>
/// API sözleşmesi (OpenAPI 3.1): yeni bir arayüz bu belgeye bakarak yazılabilsin. Geliştirmede /openapi/v1.json'dan sunulur;
/// depodaki kopyası docs/api/openapi.json (ApiDocumentationTests, sözleşme değişip kopya güncellenmezse düşer).
/// Hata yanıtları, oturum, eşzamanlı düzenleme (ETag / If-Match) ve istek sınırı burada, uç nokta özniteliklerinden üretilir.
/// </summary>
public static partial class ApiDocumentation
{
    public const string CookieScheme = "cookie";
    public const string ErrorSchema = "ErrorResponse";

    private const string Description = """
        MRV-TR sunucu API'si.

        **Oturum:** `POST /api/auth/login` başarılı olunca `mrvtr.auth` çerezi verilir; sonraki istekler bu çerezle yapılır.
        Oturum yoksa 401, yetki yoksa 403 döner (yönlendirme yapılmaz).

        **Hata biçimi:** hata yanıtlarının gövdesi `{ "message": "…", "code": "…" }` biçimindedir; `message` kullanıcıya
        gösterilebilir (İngilizce; arayüz Türkçeye çevirir), `code` sabittir ve istemci kararını ona göre verir. Genel kodlar:
        `bad_request` (400), `unauthorized` (401), `forbidden` (403), `not_found` (404), `conflict` (409), `invalid` (422),
        `rate_limited` (429), `server_error` (500), `unavailable` (503). Özel kodlar: `stale_version` (kayıt bu arada değişti),
        `record_locked` (sunulmuş / kilitli kayıt değiştirilemez), `duplicate_report` (rapor zaten var; `reportId`). Gövdesiz
        hatalarda (ör. oturumsuz 401) yalnız `code` döner. Reddedilen bir işlem denetim kaydına yazıldıysa `"recorded": true` eklenir.
        Beklenmeyen hatalarda (500) iç ayrıntı verilmez; `requestId` destek ekibinin loglarda arayacağı numaradır.

        **İstek numarası:** her yanıtta `X-Request-Id` başlığı vardır.

        **Eşzamanlı düzenleme:** emisyon raporu ve izleme planı yanıtları `ETag` başlığı taşır. Değiştiren isteklerde bu değer
        `If-Match` başlığıyla geri gönderilirse ve kayıt bu arada başkası tarafından değiştirildiyse istek 412 ile reddedilir.

        **İstek sınırı:** giriş ve kayıt / kurtarma uç noktalarında istemci adresi başına dakikalık sınır vardır (429, `Retry-After`).
        """;

    [GeneratedRegex(@"^api/(emission-reports|monitoring-plans)/\{id[^}]*\}", RegexOptions.IgnoreCase)]
    private static partial Regex VersionedPath();

    public static IServiceCollection AddApiDocumentation(this IServiceCollection services) =>
        services.AddOpenApi(o =>
        {
            o.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo { Title = "MRV-TR API", Version = "v1", Description = Description };
                document.Servers?.Clear();   // adres ortama göre değişir; belge her ortamda aynı kalsın
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[CookieScheme] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey, In = ParameterLocation.Cookie, Name = "mrvtr.auth",
                    Description = "POST /api/auth/login ile alınan oturum çerezi.",
                };
                document.Components.Schemas ??= new Dictionary<string, IOpenApiSchema>();
                document.Components.Schemas[ErrorSchema] = new OpenApiSchema
                {
                    Type = JsonSchemaType.Object,
                    Required = new HashSet<string> { "code" },
                    Properties = new Dictionary<string, IOpenApiSchema>
                    {
                        ["message"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "Kullanıcıya gösterilebilecek açıklama." },
                        ["code"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "Sabit hata kodu (ör. not_found, invalid, stale_version, record_locked)." },
                        ["recorded"] = new OpenApiSchema { Type = JsonSchemaType.Boolean, Description = "Reddedilen deneme denetim kaydına yazıldı." },
                        ["requestId"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "Yalnız 500'de: loglarda aranacak istek numarası." },
                    },
                };
                return Task.CompletedTask;
            });

            o.AddOperationTransformer((operation, context, _) =>
            {
                var metadata = context.Description.ActionDescriptor.EndpointMetadata;
                var method = context.Description.HttpMethod?.ToUpperInvariant() ?? "GET";
                var path = context.Description.RelativePath ?? "";
                var anonymous = metadata.OfType<IAllowAnonymous>().Any() || !metadata.OfType<IAuthorizeData>().Any();
                var write = method is "POST" or "PUT" or "PATCH" or "DELETE";
                operation.Responses ??= new OpenApiResponses();

                void Error(int status, string description) =>
                    operation.Responses.TryAdd(status.ToString(), new OpenApiResponse
                    {
                        Description = description,
                        Content = new Dictionary<string, OpenApiMediaType>
                        {
                            ["application/json"] = new() { Schema = new OpenApiSchemaReference(ErrorSchema, context.Document) },
                        },
                    });

                if (!anonymous)
                {
                    operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(CookieScheme, context.Document)] = [] }];
                    Error(401, "Oturum yok ya da süresi doldu.");
                    Error(403, "Bu işlem için yetkiniz yok.");
                }
                if (path.Contains('{')) Error(404, "Kayıt bulunamadı ya da bu kullanıcı göremiyor.");
                if (write)
                {
                    Error(400, "İstek eksik ya da hatalı.");
                    Error(409, "İşlem kaydın şu anki durumuyla çelişiyor (ör. aynı kayıt zaten var).");
                    Error(422, "İş kuralı ihlali (ör. dönem ya da tarih geçersiz).");
                }
                if (VersionedPath().IsMatch(path))
                {
                    if (write)
                    {
                        operation.Parameters ??= [];
                        operation.Parameters.Add(new OpenApiParameter
                        {
                            Name = "If-Match", In = ParameterLocation.Header, Required = false,
                            Description = "Kaydın okunduğu andaki ETag. Kayıt bu arada değiştiyse istek 412 ile reddedilir.",
                            Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                        });
                        Error(412, "Kayıt siz düzenlerken başka biri tarafından değiştirildi; yeniden okuyup tekrar deneyin.");
                    }
                }
                if (metadata.OfType<EnableRateLimitingAttribute>().Any())
                    Error(429, "Çok fazla deneme; Retry-After başlığındaki süre kadar bekleyin.");
                Error(500, "Beklenmeyen hata; yanıttaki requestId ile destek ekibine bildirin.");
                return Task.CompletedTask;
            });
        });
}
