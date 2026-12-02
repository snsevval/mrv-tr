namespace MrvTr.Api.Services;

/// <summary>
/// B26: e-postalardaki bağlantıların adresi (arayüzün açık olduğu adres, API'nin değil).
/// Sıra: App:PublicUrl → isteğin Origin başlığı (yalnız Cors:Origins listesindeyse; aksi halde saldırgan kendi adresine
/// belirteçli bağlantı ürettirebilirdi) → isteğin kendi adresi (tek konteyner kurulumunda arayüz ile API aynı adrestedir).
/// </summary>
public static class PublicUrl
{
    public static string Resolve(HttpRequest request, IConfiguration config)
    {
        var configured = config["App:PublicUrl"];
        if (!string.IsNullOrWhiteSpace(configured)) return configured.TrimEnd('/');
        var origin = request.Headers.Origin.ToString().TrimEnd('/');
        var allowed = config.GetSection("Cors:Origins").Get<string[]>() ?? [];
        if (origin.Length > 0 && allowed.Any(a => string.Equals(a.TrimEnd('/'), origin, StringComparison.OrdinalIgnoreCase)))
            return origin;
        return $"{request.Scheme}://{request.Host}".TrimEnd('/');
    }
}
