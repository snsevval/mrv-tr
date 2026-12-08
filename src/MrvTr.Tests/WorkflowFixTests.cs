using MrvTr.Infrastructure.Email;
using MrvTr.Domain;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>Birleşik test raporu (2026-12-02) iş akışı bulgularının regresyon testleri.</summary>
public class WorkflowFixTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    private static Task<HttpResponseMessage> Tr(HttpClient c, string id, string trigger) =>
        c.PostAsJsonAsync($"/api/emission-reports/{id}/transition", new { trigger });

    /// <summary>B17: gemiyi bırakan şirket, sorumlu olduğu dönemin raporunu tamamlar; o dönemin doğrulayıcısı doğrular.</summary>
    [Fact]
    public async Task B17_company_that_released_ship_can_complete_its_partial_report()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9308182", regime = "Mrv", period = TurkeyTime.Today.Year });
        Assert.True(create.IsSuccessStatusCode, await create.Content.ReadAsStringAsync());
        var id = J(await create.Content.ReadAsStringAsync()).GetProperty("id").GetString()!;

        (await sirket.PostAsJsonAsync("/api/fleet/ships/9308182/release", new { })).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.OK, (await sirket.GetAsync($"/api/emission-reports/{id}")).StatusCode);
        var sent = await Tr(sirket, id, "Gonder");
        Assert.True(sent.IsSuccessStatusCode, await sent.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await dogrulayici.GetAsync($"/api/emission-reports/{id}")).StatusCode);
        var ok = await Tr(dogrulayici, id, "Dogrula");
        Assert.True(ok.IsSuccessStatusCode, await ok.Content.ReadAsStringAsync());
        var sub = await Tr(sirket, id, "IdareyeSun");
        Assert.True(sub.IsSuccessStatusCode, await sub.Content.ReadAsStringAsync());

        // başka şirket yine erişemez
        Assert.Equal(HttpStatusCode.NotFound, (await Tr(await LoginAsync("digersirket"), id, "YenidenDuzenle")).StatusCode);
    }

    /// <summary>B22: yeni şirketin devir tarihi önceki şirketin sorumluluk dönemiyle çakışamaz.</summary>
    [Fact]
    public async Task B22_takeover_date_cannot_overlap_previous_company_period()
    {
        var sirket = await LoginAsync("sirket");
        var diger = await LoginAsync("digersirket");
        (await sirket.PostAsJsonAsync("/api/fleet/ships/9127459/release", new { })).EnsureSuccessStatusCode();
        var today = TurkeyTime.Today;
        object Reg(DateOnly d) => new { imo = "9127459", name = "ALLEGRI", shipType = "Container ship", flag = "Malta", effectiveDate = d.ToString("yyyy-MM-dd") };
        var overlap = await diger.PostAsJsonAsync("/api/fleet/ships", Reg(new DateOnly(today.Year, 1, 1)));
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);
        Assert.Contains("overlaps", J(await overlap.Content.ReadAsStringAsync()).GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.Created, (await diger.PostAsJsonAsync("/api/fleet/ships", Reg(today))).StatusCode);
    }

    /// <summary>H41: revizyon açılınca eski DoC geçerliliğini yitirir; yeniden doğrulamada yeni VR/DoC geçerli olur.</summary>
    [Fact]
    public async Task H41_old_doc_is_invalid_after_revision_and_reverification()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2025 });
        Assert.True(create.IsSuccessStatusCode, await create.Content.ReadAsStringAsync());
        var id = J(await create.Content.ReadAsStringAsync()).GetProperty("id").GetString()!;
        var today = TurkeyTime.Today.ToString("yyyy-MM-dd");
        async Task Verify()
        {
            (await Tr(sirket, id, "Gonder")).EnsureSuccessStatusCode();
            (await Tr(dogrulayici, id, "Dogrula")).EnsureSuccessStatusCode();
            (await dogrulayici.PostAsJsonAsync($"/api/emission-reports/{id}/verification-reports", new
            {
                mpNotInThetis = true, vrDate = today, vrSignatory = "Doğrulayıcı Yöneticisi", docIssueDate = today,
                verificationStatement = "Free from material misstatements.",
            })).EnsureSuccessStatusCode();
        }
        string?[] Docs(JsonElement r) => r.GetProperty("versions").EnumerateArray().OrderBy(v => v.GetProperty("version").GetInt32())
            .Select(v => v.GetProperty("docStatus").GetString()).ToArray();
        string? ListDoc() => J(sirket.GetStringAsync("/api/emission-reports").Result).GetProperty("reports").EnumerateArray()
            .First(r => r.GetProperty("id").GetString() == id).GetProperty("docStatus").GetString();

        await Verify();
        Assert.Equal(new[] { "Valid" }, Docs(J(await sirket.GetStringAsync($"/api/emission-reports/{id}/verification-reports"))));
        (await Tr(sirket, id, "IdareyeSun")).EnsureSuccessStatusCode();
        (await Tr(sirket, id, "YenidenDuzenle")).EnsureSuccessStatusCode();
        Assert.Equal(new[] { "Invalid" }, Docs(J(await sirket.GetStringAsync($"/api/emission-reports/{id}/verification-reports"))));
        Assert.Equal("Invalid", ListDoc());

        await Verify();
        Assert.Equal(new[] { "Invalid", "Valid" }, Docs(J(await sirket.GetStringAsync($"/api/emission-reports/{id}/verification-reports"))));
        Assert.Equal("Valid", ListDoc());
    }

    /// <summary>H38, H39, N1, H40: idari işlemler gerekçe ister ve şirkete bildirilir; yanıt yalnız açık talepte; her rol yalnız kendi geçişlerini görür; idare VR'leri görür.</summary>
    [Fact]
    public async Task Authority_actions_require_content_notify_company_and_response_needs_open_request()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var idare = await LoginAsync("idare");
        var diger = sirket;   // raporu veren şirket
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2023 });
        Assert.True(create.IsSuccessStatusCode, await create.Content.ReadAsStringAsync());
        var id = J(await create.Content.ReadAsStringAsync()).GetProperty("id").GetString()!;
        Task<HttpResponseMessage> T(HttpClient c, string t, string? note) => c.PostAsJsonAsync($"/api/emission-reports/{id}/transition", new { trigger = t, note });

        (await T(diger, "Gonder", null)).EnsureSuccessStatusCode();
        (await T(dogrulayici, "Dogrula", null)).EnsureSuccessStatusCode();
        (await T(diger, "IdareyeSun", null)).EnsureSuccessStatusCode();

        // N1: her rol yalnız kendi geçişlerini görür
        string[] Triggers(HttpClient c) => J(c.GetStringAsync($"/api/emission-reports/{id}").Result).GetProperty("availableTriggers").EnumerateArray().Select(x => x.GetString()!).ToArray();
        Assert.DoesNotContain("IdariKararVer", Triggers(diger));
        Assert.DoesNotContain("EkBilgiYanitla", Triggers(diger));   // açık talep yok
        Assert.Contains("IdariKararVer", Triggers(idare));

        // H39: talep yokken yanıt verilemez
        Assert.Equal(HttpStatusCode.Conflict, (await T(diger, "EkBilgiYanitla", "answer")).StatusCode);
        // H38: içeriksiz idari işlem reddedilir; içerikli olan şirkete bildirilir
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await T(idare, "EkBilgiIste", null)).StatusCode);
        var before = factory.Mail?.Sent.Count ?? 0;
        (await T(idare, "EkBilgiIste", "Please provide bunker delivery notes.")).EnsureSuccessStatusCode();
        Assert.Contains(factory.Mail!.Sent.Skip(before), m => m.Subject.Contains("ek bilgi istedi"));
        Assert.Contains("EkBilgiYanitla", Triggers(diger));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await T(diger, "EkBilgiYanitla", "")).StatusCode);
        (await T(diger, "EkBilgiYanitla", "BDNs uploaded to Docs.")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await T(diger, "EkBilgiYanitla", "again")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await T(idare, "IdariKararVer", " ")).StatusCode);
        (await T(idare, "IdariKararVer", "Report accepted.")).EnsureSuccessStatusCode();

        // H40: idare VR revizyon sekmesini görür
        Assert.Equal(HttpStatusCode.OK, (await idare.GetAsync($"/api/emission-reports/{id}/verification-reports")).StatusCode);
    }

    /// <summary>B26: e-posta bağlantı adresi — tanımlıysa App:PublicUrl; yoksa izinli arayüz adresi (Origin); sahte Origin kullanılmaz.</summary>
    [Fact]
    public void B26_public_url_uses_configured_or_allowed_origin_only()
    {
        Microsoft.Extensions.Configuration.IConfiguration Cfg(params (string, string)[] kv) => new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(kv.Select(x => new KeyValuePair<string, string?>(x.Item1, x.Item2))).Build();
        Microsoft.AspNetCore.Http.HttpRequest Req(string? origin)
        {
            var ctx = new Microsoft.AspNetCore.Http.DefaultHttpContext();
            ctx.Request.Scheme = "http"; ctx.Request.Host = new Microsoft.AspNetCore.Http.HostString("localhost:5080");
            if (origin is not null) ctx.Request.Headers.Origin = origin;
            return ctx.Request;
        }
        var allowed = Cfg(("Cors:Origins:0", "http://localhost:5173"));
        Assert.Equal("http://localhost:5173", MrvTr.Api.Services.PublicUrl.Resolve(Req("http://localhost:5173"), allowed));
        Assert.Equal("http://localhost:5080", MrvTr.Api.Services.PublicUrl.Resolve(Req("https://evil.example"), allowed));
        Assert.Equal("https://mrv.example", MrvTr.Api.Services.PublicUrl.Resolve(Req("http://localhost:5173"),
            Cfg(("App:PublicUrl", "https://mrv.example/"), ("Cors:Origins:0", "http://localhost:5173"))));
    }

    /// <summary>B11: SMTP hatası yutulmaz; kayıt yanıtı e-postanın gönderilemediğini söyler.</summary>
    [Fact]
    public async Task B11_smtp_failure_is_reported_to_the_registrant()
    {
        factory.CreateClient();
        var broken = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Email:Smtp:Host", "127.0.0.1");
            b.UseSetting("Email:Smtp:Port", "1");
            b.UseSetting("Email:Smtp:EnableSsl", "false");
            b.ConfigureServices(services =>
            {
                foreach (var d in services.Where(d => d.ServiceType == typeof(MrvTr.Infrastructure.Email.EmailSender)).ToList()) services.Remove(d);
                services.AddScoped<MrvTr.Infrastructure.Email.EmailSender>();
            });
        }).CreateClient();
        var r = await broken.PostAsJsonAsync("/api/registration", new
        {
            name = "Mail Test", email = "b11@example.com", retypeEmail = "b11@example.com", registeringAs = "Company",
            telephone = "123456", address = "Street 1", city = "City", country = "Türkiye", notRobot = true,
        });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
        Assert.Contains("could not be sent", J(await r.Content.ReadAsStringAsync()).GetProperty("message").GetString());
    }

    /// <summary>B15: sistemde kayıtlı olmayan doğrulayıcıya ortaklık isteği gönderilemez.</summary>
    [Fact]
    public async Task B15_partnership_with_unregistered_verifier_is_rejected()
    {
        var sirket = await LoginAsync("sirket");
        var r = await sirket.PostAsJsonAsync("/api/partnerships", new
        {
            companyRef = "x", companyNumber = "1", companyName = "Örnek Denizcilik", companyCountry = "Türkiye",
            verifierNumber = "999", verifierName = "Sample Verifier Ltd", verifierCountry = "Malta", accreditation = "Accredited",
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
    }

    /// <summary>H33 / H69: doğrulayıcının iade gerekçesi şirkete e-postayla gider ve rapor geçmişinde kalır.</summary>
    [Fact]
    public async Task H33_verifier_return_reason_is_sent_to_company()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2022 });
        Assert.True(create.IsSuccessStatusCode, await create.Content.ReadAsStringAsync());
        var id = J(await create.Content.ReadAsStringAsync()).GetProperty("id").GetString()!;
        (await Tr(sirket, id, "Gonder")).EnsureSuccessStatusCode();
        (await Tr(dogrulayici, id, "DogrulamayaBasla")).EnsureSuccessStatusCode();
        var before = factory.Mail?.Sent.Count ?? 0;
        (await dogrulayici.PostAsJsonAsync($"/api/emission-reports/{id}/transition",
            new { trigger = "DuzeltmeIste", note = "ER document version generated|Verifier|Fuel consumption of AE1 is missing." })).EnsureSuccessStatusCode();
        Assert.Contains(factory.Mail!.Sent.Skip(before), m => m.Subject.Contains("şirkete iade edildi"));
        var ev = J(await sirket.GetStringAsync($"/api/emission-reports/{id}")).GetProperty("events").EnumerateArray()
            .Last(e => e.GetProperty("trigger").GetString() == "DuzeltmeIste");
        Assert.Contains("Fuel consumption of AE1 is missing.", ev.GetProperty("note").GetString());
    }

    /// <summary>H47: yeni bayrak devleti hesabı etkinleşince sistem yöneticisine e-posta gider.</summary>
    [Fact]
    public async Task H47_new_flag_state_application_notifies_system_admin()
    {
        var c = factory.CreateClient();
        var reg = await c.PostAsJsonAsync("/api/registration", new
        {
            name = "Portuguese Flag", email = "pt@flag.example", retypeEmail = "pt@flag.example", registeringAs = "Flag State",
            telephone = "123456", address = "Street 1", city = "Lisbon", country = "Portugal", notRobot = true,
        });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var link = J(await reg.Content.ReadAsStringAsync()).GetProperty("activationLink").GetString()!;
        var before = factory.Mail?.Sent.Count ?? 0;
        (await c.PostAsJsonAsync("/api/registration/activate", new { token = link[(link.LastIndexOf('/') + 1)..], username = "h47pt",
            password = "Deneme!123", retypePassword = "Deneme!123" })).EnsureSuccessStatusCode();
        Assert.Contains(factory.Mail!.Sent.Skip(before), m => m.Subject.Contains("Onay bekleyen yeni Bayrak Devleti hesabı"));
    }

    /// <summary>Gece 00:00–03:00 arasında da Türkiye'nin günü kullanılır.</summary>
    [Fact]
    public void Today_follows_turkish_time() =>
        Assert.Equal(new DateOnly(2026, 12, 4), TurkeyTime.DateOf(new DateTime(2026, 12, 3, 21, 30, 0, DateTimeKind.Utc)));
}
