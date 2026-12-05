using System.Text.Json;
using System.Text.Json.Nodes;

namespace MrvTr.Tests;

/// <summary>
/// API sözleşmesi (OpenAPI) depoda docs/api/openapi.json olarak durur; yeni arayüzü yazan ekip bu dosyaya bakar.
/// Sözleşme değişip dosya güncellenmezse bu test düşer: değişiklik bilinçli ise dosyayı yenileyin:
/// <c>UPDATE_API_SNAPSHOT=1 dotnet test --filter ApiDocumentationTests</c>
/// </summary>
public class ApiDocumentationTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static string SnapshotPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "MrvTr.sln"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "docs", "api", "openapi.json");
    }

    private static string Normalize(string json) =>
        JsonNode.Parse(json)!.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }).Replace("\r\n", "\n") + "\n";

    private async Task<JsonElement> DocumentAsync() =>
        JsonDocument.Parse(await factory.CreateClient().GetStringAsync("/openapi/v1.json")).RootElement;

    [Fact]
    public async Task Committed_api_contract_matches_the_running_api()
    {
        var actual = Normalize(await factory.CreateClient().GetStringAsync("/openapi/v1.json"));
        var path = SnapshotPath();
        if (Environment.GetEnvironmentVariable("UPDATE_API_SNAPSHOT") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, actual);
        }
        Assert.True(File.Exists(path), "docs/api/openapi.json yok: UPDATE_API_SNAPSHOT=1 ile üretin.");
        var expected = (await File.ReadAllTextAsync(path)).Replace("\r\n", "\n");
        Assert.True(expected == actual,
            "API sözleşmesi değişti ama docs/api/openapi.json güncellenmedi. Değişiklik bilinçli ise: " +
            "UPDATE_API_SNAPSHOT=1 dotnet test --filter ApiDocumentationTests (ve farkı yeni arayüz ekibine bildirin).");
    }

    [Fact]
    public async Task Every_api_endpoint_is_documented()
    {
        var paths = (await DocumentAsync()).GetProperty("paths").EnumerateObject()
            .Select(p => p.Name.TrimStart('/')).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // uç nokta envanteri (yetki matrisinin kullandığı liste) ile karşılaştır: rota kısıtları ({id:guid}) belgede yazılmaz
        var missing = ApiEndpoint.All(factory.Services)
            .Select(e => System.Text.RegularExpressions.Regex.Replace(e.Route, @"\{([^}:?]+)[^}]*\}", "{$1}"))
            .Where(r => r.StartsWith("api/", StringComparison.OrdinalIgnoreCase) && !paths.Contains(r))
            // sağlık yoklamaları altyapı içindir (yük dengeleyici / konteyner); docs/operations.md'de anlatılır
            .Where(r => !r.StartsWith("api/health/", StringComparison.OrdinalIgnoreCase))
            .Distinct().ToList();
        Assert.True(missing.Count == 0, "Belgede olmayan uç noktalar: " + string.Join(", ", missing));
    }

    [Fact]
    public async Task Errors_session_and_concurrency_are_described()
    {
        var doc = await DocumentAsync();
        Assert.True(doc.GetProperty("components").GetProperty("schemas").TryGetProperty("ErrorResponse", out _));
        Assert.True(doc.GetProperty("components").GetProperty("securitySchemes").TryGetProperty("cookie", out _));

        var report = doc.GetProperty("paths").GetProperty("/api/emission-reports/{id}");
        var get = report.GetProperty("get").GetProperty("responses");
        Assert.True(get.GetProperty("200").TryGetProperty("content", out _), "rapor ayrıntısının yanıt şeması belgede olmalı");
        foreach (var code in new[] { "401", "403", "404", "500" }) Assert.True(get.TryGetProperty(code, out _), $"GET rapor: {code} yok");

        var transition = doc.GetProperty("paths").GetProperty("/api/emission-reports/{id}/transition").GetProperty("post");
        Assert.True(transition.GetProperty("responses").TryGetProperty("412", out _));
        Assert.Contains(transition.GetProperty("parameters").EnumerateArray(), p => p.GetProperty("name").GetString() == "If-Match");

        var login = doc.GetProperty("paths").GetProperty("/api/auth/login").GetProperty("post");
        Assert.True(login.GetProperty("responses").TryGetProperty("429", out _));
        Assert.False(login.TryGetProperty("security", out _), "giriş oturum gerektirmez");
    }
}
