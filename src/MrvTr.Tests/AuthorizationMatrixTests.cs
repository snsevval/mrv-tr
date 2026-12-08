using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using MrvTr.Infrastructure.Persistence;
using Xunit.Abstractions;

namespace MrvTr.Tests;

/// <summary>
/// Yetki matrisi: sistemdeki BÜTÜN uç noktalar, uygulamanın yönlendirme tablosundan okunarak denenir.
/// Yeni bir uç nokta eklendiğinde bu testler onu kendiliğinden kapsar; sınıflandırılmamış açık uç nokta testi kırar.
///
/// 1. Oturumsuz erişime açık uç noktalar yalnız bilinen listedekilerdir.
/// 2. Korumalı her uç nokta oturumsuz istekte 401 döner.
/// 3. Yönetici uç noktaları (api/admin/*) yalnız sistem yöneticisine açıktır.
/// 4. Kurumlar arası izolasyon: bir kurumun kaydına giden HER uç nokta, yetkisiz kurum için 403/404 döner
///    ve listeler başka kurumun verisini içermez.
/// </summary>
public partial class AuthorizationMatrixTests(PostgresApiFactory factory, ITestOutputHelper output) : IClassFixture<PostgresApiFactory>
{
    private static readonly HashSet<string> PublicEndpoints =
    [
        "POST api/auth/login", "POST api/auth/logout", "GET api/auth/me",
        "POST api/auth/forgot-password", "POST api/auth/forgot-username", "POST api/auth/reset-password",
        "POST api/registration", "POST api/registration/activate", "GET api/registration/activation/{token}",
        "GET api/Health", "GET api/health/live", "GET api/health/ready", "GET api/public/info",
    ];

    private IReadOnlyList<ApiEndpoint> Endpoints()
    {
        _ = factory.CreateClient();   // uygulamayı ayağa kaldırır
        return ApiEndpoint.All(factory.Services);
    }

    private async Task<HttpClient> LoginAsync(string user)
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return client;
    }

    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    [GeneratedRegex(@"\{(\w+)(?::[^}]+)?\}")]
    private static partial Regex RouteParam();

    /// <summary>Şablondaki parametreleri doldurur. Verilmeyen parametreye rastgele değer: kayıt bulunamaz.</summary>
    private static string Url(ApiEndpoint e, Func<string, string?> value) =>
        "/" + RouteParam().Replace(e.Route, m => Uri.EscapeDataString(value(m.Groups[1].Value) ?? Guid.NewGuid().ToString()));

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, ApiEndpoint e, string url, object? body = null)
    {
        using var req = new HttpRequestMessage(new HttpMethod(e.Method), url);
        if (e.Method is not ("GET" or "DELETE")) req.Content = JsonContent.Create(body ?? new { });
        var r = await client.SendAsync(req);
        if (r.StatusCode != HttpStatusCode.UnsupportedMediaType) return r;
        // Dosya formu bekleyen uç nokta (ör. belge yükleme): aynı isteği form olarak tekrarla
        using var form = new HttpRequestMessage(new HttpMethod(e.Method), url) { Content = FormBody(body) };
        return await client.SendAsync(form);
    }

    private static MultipartFormDataContent FormBody(object? body)
    {
        var form = new MultipartFormDataContent();
        if (body is not null)
            foreach (var p in body.GetType().GetProperties()) form.Add(new StringContent(p.GetValue(body)?.ToString() ?? ""), p.Name);
        form.Add(new ByteArrayContent("test"u8.ToArray()), "file", "test.txt");
        return form;
    }

    // ---------- kurban verisi ----------

    /// <summary>"sirket" (Örnek Denizcilik) adına oluşturulan, başkalarının erişmemesi gereken kayıtlar.</summary>
    private sealed record Victim(string Imo, string UnassignedImo, Guid PlanId, Guid ReportId, Guid UnassignedPlanId, Guid UnassignedReportId,
        Guid PartnershipId, string CompanyRef, Guid DocumentId, string ConfigUserId, Guid VoyageId, string ShipName);

    // xUnit her test için sınıfın yeni örneğini oluşturur; kurban verisi veritabanı (fabrika) başına bir kez oluşturulur
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PostgresApiFactory, Task<Victim>> Victims = new();

    private Task<Victim> VictimAsync() => Victims.GetValue(factory, _ => CreateVictimAsync());

    private async Task<Victim> CreateVictimAsync()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        async Task<JsonElement> Post(string url, object body)
        {
            var r = await sirket.PostAsJsonAsync(url, body);
            var text = await r.Content.ReadAsStringAsync();
            Assert.True(r.IsSuccessStatusCode, $"Kurban verisi oluşturulamadı: {url} → {(int)r.StatusCode} {text}");
            return J(text);
        }

        // s1 (9308182): doğrulayıcıya atanmış; s3 (9127459): doğrulayıcıya atanmamış
        var plan = await Post("/api/monitoring-plans", new { imo = "9308182", regime = "Mrv", title = "Kurban MP" });
        var report = await Post("/api/emission-reports", new { imo = "9308182", regime = "Mrv", period = 2020 });
        var planS3 = await Post("/api/monitoring-plans", new { imo = "9127459", regime = "Mrv", title = "Atanmamış MP" });
        var reportS3 = await Post("/api/emission-reports", new { imo = "9127459", regime = "Mrv", period = 2021 });
        await Post("/api/fleet/ships/9308182/voyages", new
        {
            departurePort = "TRIST", arrivalPort = "NLRTM", departureDate = "2020-03-01", arrivalDate = "2020-03-04",
            distanceNm = 3000, seaHours = 190, etsYear = 2020, iceClass = false,
            fuels = new[] { new { fuelKey = "HFO", mass = 50m, category = "EU–EU" } },
        });
        var voyageId = J(await sirket.GetStringAsync("/api/fleet/ships/9308182/voyages")).GetProperty("voyages")[0].GetProperty("id").GetGuid();

        var company = await Post("/api/config/companies", new
        {
            nature = "ISM Company", number = "5428562", name = "Kurban Shipping", address = "Adres", city = "İstanbul", country = "Türkiye", ppb = "Europe",
            contact = new { name = "Ali Veli", phone = "2120000000", email = "ali@example.com" },
        });
        var companyRef = company.GetProperty("id").GetString()!;
        var upload = await sirket.PostAsync("/api/documents", FormBody(new { ownerType = "company", owner = companyRef }));
        Assert.True(upload.IsSuccessStatusCode, "Belge yüklenemedi: " + await upload.Content.ReadAsStringAsync());
        var documentId = J(await upload.Content.ReadAsStringAsync()).GetProperty("id").GetGuid();

        await Post("/api/config/users", new
        {
            userName = "kurban.kullanici", fullName = "Kurban Kullanıcı", password = "Gecici!123", email = "kurban@example.com",
            telephone = "2120000001", address = "Adres", city = "İstanbul", country = "Türkiye",
        });
        var configUserId = J(await sirket.GetStringAsync("/api/config/users")).GetProperty("users").EnumerateArray()
            .First(u => u.GetProperty("userName").GetString() == "kurban.kullanici").GetProperty("id").GetString()!;

        var verifierId = J(await dogrulayici.GetStringAsync("/api/auth/me")).GetProperty("organizationId").GetString();
        var partnership = await Post("/api/partnerships", new
        {
            companyRef = "matris-1", companyNumber = "1", companyName = "Örnek Denizcilik", companyCountry = "Türkiye",
            verifierNumber = "343", verifierName = "Örnek Doğrulama Kuruluşu", verifierCountry = "Türkiye", accreditation = "x", verifierId,
        });

        return new Victim("9308182", "9127459", plan.GetProperty("id").GetGuid(), report.GetProperty("id").GetGuid(),
            planS3.GetProperty("id").GetGuid(), reportS3.GetProperty("id").GetGuid(), partnership.GetProperty("id").GetGuid(),
            companyRef, documentId, configUserId, voyageId, "TURKON EGYPT");
    }

    // ---------- 4. kurumlar arası izolasyon ----------

    /// <summary>Tasarım gereği başka kurumun gemisi üzerinde çalışan uç noktalar (izolasyon kapsamı dışında).</summary>
    private static readonly HashSet<string> CrossCompanyByDesign =
    [
        "GET api/fleet/ships/lookup/{imo}",            // gemi eklerken sicil sorgusu: gemi kimin filosunda olursa olsun bulunur
        "POST api/fleet/ships/{imo}/wrong-company",    // gemiyi eklemek isteyen şirket, geminin yanlış şirkette olduğunu bildirir
    ];

    /// <summary>Uç noktanın şablonundaki parametreleri kurbanın kayıtlarıyla doldurur; kurbana ait değilse null.</summary>
    private static Func<string, string?>? VictimParams(ApiEndpoint e, Victim v, bool unassigned)
    {
        if (CrossCompanyByDesign.Contains(e.Key)) return null;
        string Report() => (unassigned ? v.UnassignedReportId : v.ReportId).ToString();
        string Plan() => (unassigned ? v.UnassignedPlanId : v.PlanId).ToString();
        Func<string, string?> With(string name, string value) => p => p == name ? value : p == "key" ? "company" : null;
        return e.Route switch
        {
            var r when r.StartsWith("api/emission-reports/{id") => With("id", Report()),
            var r when r.StartsWith("api/monitoring-plans/{id") => With("id", Plan()),
            var r when r.StartsWith("api/partnerships/{id") => With("id", v.PartnershipId.ToString()),
            var r when r.StartsWith("api/documents/{id") => With("id", v.DocumentId.ToString()),
            var r when r.StartsWith("api/config/users/{id") => With("id", v.ConfigUserId),
            var r when r.StartsWith("api/config/companies/{companyRef") => With("companyRef", v.CompanyRef),
            // sefer düzeltmesi: kurbanın gerçek seferi
            var r when r.StartsWith("api/fleet/ships/{imo}/voyages/{id") =>
                p => p == "imo" ? (unassigned ? v.UnassignedImo : v.Imo) : p == "id" ? v.VoyageId.ToString() : null,
            var r when r.StartsWith("api/fleet/ships/{imo") => With("imo", unassigned ? v.UnassignedImo : v.Imo),
            _ => null,
        };
    }

    /// <summary>
    /// Geçerli gövde: boş gövde model doğrulamasında (400) reddedilirse istek uç noktaya hiç girmez ve yetki kontrolü
    /// denenmemiş olur. Bu gövdelerle istek gerçekten yetki kontrolüne ulaşır.
    /// </summary>
    private static object? ValidBody(ApiEndpoint e, Victim v)
    {
        var equipment = new { name = "Saldırı", appliedTo = "Tanks", technicalDescription = "x" };
        var source = new { identification = "Saldırı", sourceClass = "Main engine", fuelTypes = "HFO" };
        var company = new
        {
            nature = "ISM Company", number = "1", name = "Saldırı", address = "Adres", city = "İstanbul", country = "Türkiye", ppb = "x",
            contact = new { name = "x", phone = "2120000000", email = "x@example.com" },
        };
        return e.Route switch
        {
            var r when r.EndsWith("/equipment") || r.Contains("/equipment/{") => equipment,
            var r when r.EndsWith("/sources") || r.Contains("/sources/{") => source,
            var r when r.EndsWith("emissions/delete") => new { ids = new[] { v.VoyageId } },
            var r when r.EndsWith("/voyages") || r.EndsWith("/voyages/{id:guid}") => new
            {
                departurePort = "TRIST", arrivalPort = "NLRTM", departureDate = "2020-05-01", arrivalDate = "2020-05-04",
                distanceNm = 1, seaHours = 1, etsYear = 2020, iceClass = false,
                fuels = new[] { new { fuelKey = "HFO", mass = 1m, category = "EU–EU" } },
            },
            var r when r.EndsWith("/voyages/upload") => new { csv = "fuelKey;mass\nHFO;1", etsYear = 2020, iceClass = false },
            var r when r.EndsWith("/clone") => new { imos = new[] { "9238064" }, sections = new[] { "company" } },
            var r when r.StartsWith("api/config/companies/") => company,
            var r when r.StartsWith("api/config/users/") && e.Method == "PUT" => new
            {
                fullName = "Saldırı", email = "saldiri@example.com", telephone = "2120000000", address = "Adres", city = "İstanbul", country = "Türkiye",
            },
            var r when r.Contains("/sections/") => new { text = "saldırı" },
            _ => null,
        };
    }

    /// <summary>Saldırganın kurbana ait her kayda giden her uç noktayı denemesi. Dönen: kabul edilmeyen yanıtlar.</summary>
    private async Task<List<string>> AttackAsync(string attacker, bool unassigned, Func<ApiEndpoint, bool> include)
    {
        var v = await VictimAsync();
        var client = await LoginAsync(attacker);
        var failures = new List<string>();
        var tried = 0;
        foreach (var e in Endpoints().Where(e => e.RequiresAuth && include(e)))
        {
            var fill = VictimParams(e, v, unassigned);
            if (fill is null) continue;
            tried++;
            var r = await SendAsync(client, e, Url(e, fill), ValidBody(e, v));
            if (r.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.NotFound))
                failures.Add($"{attacker} → {(int)r.StatusCode} {e.Key} | {Truncate(await r.Content.ReadAsStringAsync())}");
        }
        output.WriteLine($"{attacker}: {tried} uç nokta denendi, {failures.Count} kabul edilmeyen yanıt");
        Assert.True(tried > 50, $"{attacker}: beklenenden az uç nokta denendi ({tried})");
        return failures;
    }

    private static string Truncate(string s) => s.Length <= 200 ? s : s[..200] + "…";

    /// <summary>Saldırılardan sonra kurbanın kayıtları yerinde ve değişmemiş olmalı.</summary>
    private async Task AssertVictimIntactAsync()
    {
        var v = await VictimAsync();
        var sirket = await LoginAsync("sirket");
        Assert.Equal("Taslak", J(await sirket.GetStringAsync($"/api/emission-reports/{v.ReportId}")).GetProperty("status").GetString());
        Assert.Equal("Taslak", J(await sirket.GetStringAsync($"/api/monitoring-plans/{v.PlanId}")).GetProperty("status").GetString());
        var voyages = J(await sirket.GetStringAsync($"/api/fleet/ships/{v.Imo}/voyages")).GetProperty("voyages");
        Assert.Contains(voyages.EnumerateArray(), x => x.GetProperty("id").GetGuid() == v.VoyageId);
        // saldırgan seferi düzeltememiş (veri sürümü 1)
        Assert.Equal(1, voyages.EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == v.VoyageId).GetProperty("dataVersion").GetInt32());
        Assert.Equal("test", await sirket.GetStringAsync($"/api/documents/{v.DocumentId}"));
        var company = J(await sirket.GetStringAsync("/api/config/companies")).GetProperty("companies").EnumerateArray()
            .Single(c => c.GetProperty("id").GetString() == v.CompanyRef);
        Assert.Equal("Kurban Shipping", company.GetProperty("name").GetString());
        var user = J(await sirket.GetStringAsync("/api/config/users")).GetProperty("users").EnumerateArray()
            .Single(u => u.GetProperty("id").GetString() == v.ConfigUserId);
        Assert.Equal("Kurban Kullanıcı", user.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, user.GetProperty("deactivated").ValueKind);   // saldırgan pasifleştirememiş
    }

    [Fact]
    public async Task Another_company_cannot_read_or_change_any_record_of_the_company()
    {
        var failures = await AttackAsync("digersirket", unassigned: false, _ => true);
        Assert.True(failures.Count == 0, "Başka şirket, şirketin kaydına erişebildi:\n" + string.Join("\n", failures));
        await AssertVictimIntactAsync();
    }

    [Fact]
    public async Task Verifier_cannot_access_a_ship_it_is_not_assigned_to()
    {
        // Ortaklık kaydının tarafı doğrulayıcının kendisi; o uç noktalar bu senaryoya girmez
        var failures = await AttackAsync("dogrulayici", unassigned: true, e => !e.Route.StartsWith("api/partnerships"));
        Assert.True(failures.Count == 0, "Doğrulayıcı, atanmadığı geminin / şirketin kaydına erişebildi:\n" + string.Join("\n", failures));
        await AssertVictimIntactAsync();
    }

    [Fact]
    public async Task Authority_cannot_access_records_that_were_not_submitted_to_it()
    {
        // Taslak plan ve rapor, şirket yapılandırması, belgeler, ortaklıklar idareye kapalıdır
        var failures = await AttackAsync("idare", unassigned: false, _ => true);
        Assert.True(failures.Count == 0, "İdare, kendisine sunulmamış kayda erişebildi:\n" + string.Join("\n", failures));
        await AssertVictimIntactAsync();
    }

    [Fact]
    public async Task Lists_do_not_contain_other_organizations_records()
    {
        var v = await VictimAsync();
        string[] lists =
        [
            "/api/emission-reports", "/api/monitoring-plans", "/api/fleet/ships", "/api/ships", "/api/partnerships",
            "/api/messages", "/api/config/users", "/api/config/companies", $"/api/documents?ownerType=company&owner={v.CompanyRef}",
        ];
        // Saldırgan → görmemesi gereken kimlikler
        var cases = new (string User, string[] Secrets)[]
        {
            ("digersirket", [v.ReportId.ToString(), v.PlanId.ToString(), v.UnassignedReportId.ToString(), v.PartnershipId.ToString(),
                v.DocumentId.ToString(), v.ConfigUserId, v.Imo, v.ShipName, "Kurban Shipping", "kurban.kullanici"]),
            ("dogrulayici", [v.UnassignedReportId.ToString(), v.UnassignedPlanId.ToString(), v.DocumentId.ToString(), v.ConfigUserId,
                "Kurban Shipping", "kurban.kullanici"]),
            ("idare", [v.ReportId.ToString(), v.PlanId.ToString(), v.UnassignedReportId.ToString(), v.PartnershipId.ToString(),
                v.DocumentId.ToString(), v.ConfigUserId, "Kurban Shipping", "kurban.kullanici"]),
        };
        var leaks = new List<string>();
        foreach (var (user, secrets) in cases)
        {
            var client = await LoginAsync(user);
            foreach (var url in lists)
            {
                var r = await client.GetAsync(url);
                if (!r.IsSuccessStatusCode) continue;   // listeye hiç erişemiyorsa sızıntı da yok
                var body = await r.Content.ReadAsStringAsync();
                leaks.AddRange(secrets.Where(s => body.Contains(s, StringComparison.OrdinalIgnoreCase)).Select(s => $"{user} {url} → {s}"));
            }
        }
        Assert.True(leaks.Count == 0, "Listelerde başka kurumun verisi görünüyor:\n" + string.Join("\n", leaks));
    }

    [Fact]
    public async Task Administration_endpoints_are_only_for_the_system_administrator()
    {
        // Gerçek kayıt kimlikleri (rastgele kimlik "bulunamadı" der ve rol kontrolünün eksikliğini gizlerdi)
        var sistem = await LoginAsync("sistem");
        var userId = J(await sistem.GetStringAsync("/api/admin/users")).GetProperty("users").EnumerateArray()
            .First(u => u.GetProperty("userName").GetString() == "sirket").GetProperty("id").GetString();
        var accreditations = J(await sistem.GetStringAsync("/api/admin/accreditations")).GetProperty("accreditations").EnumerateArray().ToList();
        var accreditationId = accreditations.Count > 0 ? accreditations[0].GetProperty("id").GetString() : null;
        string? Param(string p) => p == "id" ? null : null;
        object? Body(ApiEndpoint e) => e.Route switch
        {
            var r when r.EndsWith("/status") => new { status = "Suspended" },
            var r when r.EndsWith("announcements") => new { text = "saldırı duyurusu", level = "Info", audience = "All" },
            var r when r.EndsWith("/suspend") => new { reason = "saldırı" },
            _ => null,
        };

        var admin = Endpoints().Where(e => e.Route.StartsWith("api/admin/")).ToList();
        Assert.NotEmpty(admin);
        var failures = new List<string>();
        foreach (var user in new[] { "sirket", "digersirket", "dogrulayici", "idare" })
        {
            var client = await LoginAsync(user);
            foreach (var e in admin)
            {
                var id = e.Route.StartsWith("api/admin/users") ? userId : e.Route.StartsWith("api/admin/accreditations") ? accreditationId : null;
                var r = await SendAsync(client, e, Url(e, p => p == "id" ? id : Param(p)), Body(e));
                if (r.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.NotFound))
                    failures.Add($"{user} → {(int)r.StatusCode} {e.Key}");
            }
        }
        Assert.True(failures.Count == 0, "Yönetici uç noktasına yönetici olmayan erişti:\n" + string.Join("\n", failures));
        // Saldırılardan sonra "sirket" hâlâ giriş yapabiliyor (askıya alınmamış)
        await LoginAsync("sirket");
    }

    // ---------- 1. envanter ----------

    [Fact]
    public void Only_known_endpoints_are_open_to_anonymous_users()
    {
        var open = Endpoints().Where(e => !e.RequiresAuth).Select(e => e.Key).ToHashSet();

        Assert.True(open.SetEquals(PublicEndpoints),
            "Oturumsuz açık uç noktalar beklenen listeyle aynı değil.\n" +
            $"Listede olmayan açık uç nokta (bilinçli değilse [Authorize] ekleyin): {string.Join(", ", open.Except(PublicEndpoints))}\n" +
            $"Listede olup artık açık olmayan: {string.Join(", ", PublicEndpoints.Except(open))}");
    }

    // ---------- 2. oturumsuz erişim ----------

    [Fact]
    public async Task Every_protected_endpoint_rejects_anonymous_requests()
    {
        var client = factory.CreateClient();
        var failures = new List<string>();
        foreach (var e in Endpoints().Where(e => e.RequiresAuth))
        {
            var r = await SendAsync(client, e, Url(e, p => p == "imo" ? "9308182" : null));
            if (r.StatusCode != HttpStatusCode.Unauthorized) failures.Add($"{e.Key} → {(int)r.StatusCode}");
        }
        Assert.True(failures.Count == 0, "Oturumsuz istekte 401 dönmeyen uç noktalar:\n" + string.Join("\n", failures));
    }
}
