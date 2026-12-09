using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// Okuma uç noktalarının yanıt biçimi (karakterizasyon testi). Her rol için her GET uç noktasının yanıtındaki bütün alan
/// yolları ve türleri (ör. <c>ships[].scopeCompanies[].details.name: string</c>) Snapshots/response-shapes.json'a kayıtlıdır.
/// Anonim nesneden tipli yanıta geçerken ya da bir alan yeniden adlandırılırken arayüzün okuduğu biçim sessizce değişmesin diye.
/// Değişiklik bilinçli ise: <c>UPDATE_API_SNAPSHOT=1 dotnet test --filter ResponseShapeTests</c>
/// </summary>
public partial class ResponseShapeTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static readonly string[] Users = ["sirket", "dogrulayici", "idare", "sistem"];

    /// <summary>JSON olmayan ya da tek kullanımlık değerle çalışan uç noktalar.</summary>
    private static readonly HashSet<string> Skipped =
    [
        "GET api/documents/{id}",                              // dosya indirme (ikili içerik)
        "GET api/emission-reports/{id}/document",              // yazdırılabilir rapor belgesi
        "GET api/registration/activation/{token}",             // tek kullanımlık aktivasyon bağlantısı
    ];

    [GeneratedRegex(@"\{([^}:?]+)[^}]*\}")]
    private static partial Regex RouteParam();

    /// <summary>Rota kısıtları olmadan: "GET api/documents/{id:guid}" → "GET api/documents/{id}".</summary>
    private static string Plain(string key) => RouteParam().Replace(key, "{$1}");

    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    /// <summary>Bütün dallar dolu olsun diye her türden birer kayıt.</summary>
    private async Task<Dictionary<string, string>> CreateDataAsync()
    {
        var sirket = await LoginAsync("sirket");
        async Task<JsonElement> Post(string url, object body)
        {
            var r = await sirket.PostAsJsonAsync(url, body);
            var text = await r.Content.ReadAsStringAsync();
            Assert.True(r.IsSuccessStatusCode, $"{url} → {(int)r.StatusCode} {text}");
            return J(text);
        }
        var plan = await Post("/api/monitoring-plans", new { imo = "9308182", regime = "Mrv", title = "Biçim MP" });
        await Post("/api/fleet/ships/9308182/voyages", new
        {
            departurePort = "TRIST", arrivalPort = "NLRTM", departureDate = "2020-03-01", arrivalDate = "2020-03-04",
            distanceNm = 3000, seaHours = 190, etsYear = 2020, iceClass = false,
            fuels = new[] { new { fuelKey = "HFO", mass = 50m, category = "EU–EU" } },
        });
        var voyages = J(await sirket.GetStringAsync("/api/fleet/ships/9308182/voyages")).GetProperty("voyages");
        await Post("/api/fleet/ships/9308182/annual-emissions", new
        {
            period = 2020, fromDate = "2020-01-01", toDate = "2020-12-31", partial = false, discriminateIce = false,
            sourceIds = voyages.EnumerateArray().Select(v => v.GetProperty("id").GetGuid()).ToArray(), manualRows = Array.Empty<object>(),
        });
        var report = await Post("/api/emission-reports", new { imo = "9308182", regime = "Mrv", period = 2020, fromAnnual = true });
        var reportId = report.GetProperty("id").GetString()!;
        await Post($"/api/emission-reports/{reportId}/transition", new { trigger = "Gonder" });

        (await sirket.PutAsJsonAsync("/api/fleet/ships/9308182/particulars", new
        {
            name = "TURKON EGYPT", shipType = "Container ship", flag = "Türkiye",
            particulars = new { ship = new { ice = "IA", gt = "12000" }, owner = new { name = "Örnek", address = "İstanbul" } },
        })).EnsureSuccessStatusCode();

        var company = await Post("/api/config/companies", new
        {
            nature = "ISM Company", number = "5428562", name = "Biçim Shipping", address = "Adres", city = "İstanbul", country = "Türkiye", ppb = "Europe",
            contact = new { name = "Ali Veli", phone = "2120000000", email = "ali@example.com" },
        });
        var form = new MultipartFormDataContent { { new StringContent("company"), "ownerType" }, { new StringContent(company.GetProperty("id").GetString()!), "owner" } };
        form.Add(new ByteArrayContent("test"u8.ToArray()), "file", "test.txt");
        (await sirket.PostAsync("/api/documents", form)).EnsureSuccessStatusCode();

        var verifierId = J(await (await LoginAsync("dogrulayici")).GetStringAsync("/api/auth/me")).GetProperty("organizationId").GetString()!;
        var partnership = await Post("/api/partnerships", new
        {
            companyRef = "bicim-1", companyNumber = "1", companyName = "Örnek Denizcilik", companyCountry = "Türkiye",
            verifierNumber = "343", verifierName = "Örnek Doğrulama Kuruluşu", verifierCountry = "Türkiye", accreditation = "x", verifierId,
        });
        var events = J(await sirket.GetStringAsync($"/api/emission-reports/{reportId}")).GetProperty("events");
        var adminUserId = J(await (await LoginAsync("sistem")).GetStringAsync("/api/admin/users")).GetProperty("users")[0].GetProperty("id").GetString()!;
        var ruleProfileId = J(await (await LoginAsync("sistem")).GetStringAsync("/api/regime-profiles")).GetProperty("profiles")[0].GetProperty("id").GetString()!;

        return new()
        {
            ["reports"] = reportId, ["plans"] = plan.GetProperty("id").GetString()!, ["imo"] = "9308182",
            ["eventId"] = events[events.GetArrayLength() - 1].GetProperty("id").GetString()!,
            ["partnerships"] = partnership.GetProperty("id").GetString()!, ["verifierId"] = verifierId, ["users"] = adminUserId,
            ["companyRef"] = company.GetProperty("id").GetString()!, ["ruleProfiles"] = ruleProfileId,
        };
    }

    private static string? Fill(string route, Dictionary<string, string> data, string param) => (route, param) switch
    {
        (_, "imo") => data["imo"],
        (_, "eventId") => data["eventId"],
        (_, "verifierId") => data["verifierId"],
        (_, "locode") => "NLRTM",
        (var r, "id") when r.StartsWith("api/emission-reports/") => data["reports"],
        (var r, "id") when r.StartsWith("api/monitoring-plans/") => data["plans"],
        (var r, "id") when r.StartsWith("api/partnerships/") => data["partnerships"],
        (var r, "id") when r.StartsWith("api/admin/users/") => data["users"],
        (var r, "id") when r.StartsWith("api/admin/regime-profiles/") || r.StartsWith("api/regime-profiles/") => data["ruleProfiles"],
        // sefer taslağı test verisinde yok (taslaklar şirket sisteminden gelir): var olmayan kimlikle yetki / bulunamadı yanıtı denetlenir
        (var r, "id") when r.StartsWith("api/fleet/voyage-drafts/") => "00000000-0000-0000-0000-000000000001",
        _ => null,
    };

    /// <summary>Yanıtın biçimi: alan yolu → gözlenen türler (null hariç; hiç değer görülmediyse "null").</summary>
    private static void Shape(JsonElement e, string path, SortedDictionary<string, SortedSet<string>> into)
    {
        void Add(string kind)
        {
            if (!into.TryGetValue(path, out var kinds)) into[path] = kinds = [];
            if (kind != "null") { kinds.Remove("null"); kinds.Add(kind); }
            else if (kinds.Count == 0) kinds.Add("null");
        }
        switch (e.ValueKind)
        {
            case JsonValueKind.Object:
                Add("object");
                foreach (var p in e.EnumerateObject()) Shape(p.Value, path == "" ? p.Name : $"{path}.{p.Name}", into);
                break;
            case JsonValueKind.Array:
                Add("array");
                foreach (var item in e.EnumerateArray()) Shape(item, path + "[]", into);
                break;
            case JsonValueKind.String: Add("string"); break;
            case JsonValueKind.Number: Add("number"); break;
            case JsonValueKind.True or JsonValueKind.False: Add("boolean"); break;
            default: Add("null"); break;
        }
    }

    private static string SnapshotPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MrvTr.sln"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "MrvTr.Tests", "Snapshots", "response-shapes.json");
    }

    [Fact]
    public async Task Read_responses_keep_their_shape()
    {
        var data = await CreateDataAsync();
        var gets = ApiEndpoint.All(factory.Services)
            .Where(e => e.Method == "GET" && !e.Route.StartsWith("api/health/") && !Skipped.Contains(Plain(e.Key)))
            .OrderBy(e => e.Route).ToList();
        var actual = new SortedDictionary<string, SortedDictionary<string, string>>(StringComparer.Ordinal);
        foreach (var user in Users)
        {
            var client = await LoginAsync(user);
            foreach (var e in gets)
            {
                var missing = false;
                var url = "/" + RouteParam().Replace(e.Route, m => Fill(e.Route, data, m.Groups[1].Value) ?? (missing = true).ToString());
                if (missing) Assert.Fail($"{e.Key}: rota parametresi için örnek değer yok (Fill'e ekleyin ya da Skipped'e alın).");
                if (Plain(e.Key) == "GET api/documents") url += $"?ownerType=company&owner={data["companyRef"]}";
                var response = await client.GetAsync(url);
                var key = $"{user} {Plain(e.Key)}";
                if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentType?.MediaType != "application/json")
                {
                    actual[key] = new() { ["(status)"] = ((int)response.StatusCode).ToString() };
                    continue;
                }
                var shape = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
                Shape(J(await response.Content.ReadAsStringAsync()), "", shape);
                actual[key] = new(shape.ToDictionary(kv => kv.Key == "" ? "(root)" : kv.Key, kv => string.Join("|", kv.Value)), StringComparer.Ordinal);
            }
        }

        var json = JsonSerializer.Serialize(actual, new JsonSerializerOptions
        {
            WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }).Replace("\r\n", "\n") + "\n";
        var path = SnapshotPath();
        if (Environment.GetEnvironmentVariable("UPDATE_API_SNAPSHOT") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, json);
        }
        Assert.True(File.Exists(path), "Snapshots/response-shapes.json yok: UPDATE_API_SNAPSHOT=1 ile üretin.");
        var expected = JsonSerializer.Deserialize<SortedDictionary<string, SortedDictionary<string, string>>>(await File.ReadAllTextAsync(path))!;

        var diffs = new List<string>();
        foreach (var key in expected.Keys.Union(actual.Keys).Order(StringComparer.Ordinal))
        {
            var a = actual.GetValueOrDefault(key) ?? []; var x = expected.GetValueOrDefault(key) ?? [];
            foreach (var f in x.Keys.Union(a.Keys).Order(StringComparer.Ordinal))
                if (x.GetValueOrDefault(f) != a.GetValueOrDefault(f))
                    diffs.Add($"{key} → {f}: beklenen {x.GetValueOrDefault(f) ?? "(yok)"}, gelen {a.GetValueOrDefault(f) ?? "(yok)"}");
        }
        Assert.True(diffs.Count == 0, "Yanıt biçimi değişti:\n" + string.Join("\n", diffs.Take(60)));
    }
}
