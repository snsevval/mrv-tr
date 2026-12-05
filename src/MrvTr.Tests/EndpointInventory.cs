using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace MrvTr.Tests;

/// <summary>Uygulamanın yönlendirme tablosundaki bütün API uç noktaları (yöntem + şablon + yetki işareti).</summary>
public sealed record ApiEndpoint(string Method, string Route, bool RequiresAuth)
{
    public string Key => $"{Method} {Route}";
    public override string ToString() => Key;

    public static IReadOnlyList<ApiEndpoint> All(IServiceProvider services) =>
        services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.TrimStart('/').StartsWith("api/", StringComparison.OrdinalIgnoreCase) == true)
            .SelectMany(e =>
            {
                var methods = e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"];
                // [AllowAnonymous] her zaman kazanır; yoksa [Authorize] varsa oturum gerekir
                var requiresAuth = e.Metadata.GetMetadata<IAllowAnonymous>() is null
                    && e.Metadata.GetOrderedMetadata<IAuthorizeData>().Any();
                return methods.Select(m => new ApiEndpoint(m, e.RoutePattern.RawText!.TrimStart('/'), requiresAuth));
            })
            .Distinct().OrderBy(e => e.Route).ThenBy(e => e.Method).ToList();
}
