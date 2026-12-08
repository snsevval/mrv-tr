using MrvTr.Infrastructure.Email;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>Birleşik test raporu (2026-12-02) güvenlik bulgularının regresyon testleri.</summary>
public class SecurityFixTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    private async Task<HttpClient> FlagState(string user, string country)
    {
        var c = factory.CreateClient();
        var email = user + "@flag.example";
        var reg = await c.PostAsJsonAsync("/api/registration", new
        {
            name = user, email, retypeEmail = email, registeringAs = "Flag State", telephone = "123456", address = "Street 1", city = "City", country, notRobot = true,
        });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var link = J(await reg.Content.ReadAsStringAsync()).GetProperty("activationLink").GetString()!;
        (await c.PostAsJsonAsync("/api/registration/activate", new { token = link[(link.LastIndexOf('/') + 1)..], username = user,
            password = "Deneme!123", retypePassword = "Deneme!123" })).EnsureSuccessStatusCode();
        var admin = await LoginAsync("sistem");
        var id = J(await admin.GetStringAsync("/api/admin/flag-states")).GetProperty("flagStates").EnumerateArray()
            .First(x => x.GetProperty("userName").GetString() == user).GetProperty("id").GetString();
        (await admin.PostAsync($"/api/admin/flag-states/{id}/confirm", null)).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = "Deneme!123" })).EnsureSuccessStatusCode();
        return c;
    }

    /// <summary>Malta bayrak devleti (H45: Türkiye bayrağını ulusal Yetkili İdare izler; Türkiye için bayrak devleti hesabı açılmaz).</summary>
    private async Task<HttpClient> MaltaFlagState()
    {
        var c = factory.CreateClient();
        var login = await c.PostAsJsonAsync("/api/auth/login", new { username = "h52malta", password = "Deneme!123" });
        return login.IsSuccessStatusCode ? c : await FlagState("h52malta", "Malta");
    }

    /// <summary>Malta bayraklı ALLEGRI (9127459) için MRV doğrulayıcısı atanır (THETIS: önce ortaklık).</summary>
    private async Task AssignAllegriVerifierAsync(HttpClient sirket, HttpClient dogrulayici)
    {
        var verifierId = J(await dogrulayici.GetStringAsync("/api/auth/me")).GetProperty("organizationId").GetString();
        var pr = await sirket.PostAsJsonAsync("/api/partnerships", new
        {
            companyRef = "allegri", companyNumber = "1", companyName = "Örnek Denizcilik", companyCountry = "Türkiye",
            verifierNumber = "343", verifierName = "Örnek Doğrulama Kuruluşu", verifierCountry = "Türkiye", accreditation = "x", verifierId,
        });
        if (pr.IsSuccessStatusCode)
            await dogrulayici.PostAsync($"/api/partnerships/{J(await pr.Content.ReadAsStringAsync()).GetProperty("id").GetString()}/accept", null);
        var assign = await sirket.PostAsJsonAsync("/api/fleet/ships/9127459/assign-verifier", new { verifierId, regime = "Mrv" });
        Assert.True(assign.IsSuccessStatusCode || assign.StatusCode == HttpStatusCode.Conflict, await assign.Content.ReadAsStringAsync());
    }

    private static Task<HttpResponseMessage> Tr(HttpClient c, string id, string trigger) =>
        c.PostAsJsonAsync($"/api/emission-reports/{id}/transition", new { trigger, note = "Test note" });

    /// <summary>H52: bayrak devleti yalnız kendi bayrağındaki gemilerin sunulmuş raporlarını görür; hiçbir raporda idari işlem yapamaz.</summary>
    [Fact]
    public async Task H52_flag_state_sees_only_its_flag_and_cannot_act_on_reports()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var idare = await LoginAsync("idare");

        // Türk bayraklı ROZA A (9126742) raporu Komisyona sunulur
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2023 });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var id = J(await create.Content.ReadAsStringAsync()).GetProperty("id").GetString()!;
        (await Tr(sirket, id, "Gonder")).EnsureSuccessStatusCode();
        (await Tr(dogrulayici, id, "Dogrula")).EnsureSuccessStatusCode();
        (await Tr(sirket, id, "IdareyeSun")).EnsureSuccessStatusCode();

        // Malta bayrak devleti: Türk bayraklı raporu listede görmez, ayrıntı 404, işlem yapamaz
        var malta = await MaltaFlagState();
        var maltaList = J(await malta.GetStringAsync("/api/emission-reports")).GetProperty("reports").EnumerateArray();
        Assert.DoesNotContain(maltaList, r => r.GetProperty("id").GetString() == id);
        Assert.Equal(HttpStatusCode.NotFound, (await malta.GetAsync($"/api/emission-reports/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Tr(malta, id, "EkBilgiIste")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Tr(malta, id, "IdariKararVer")).StatusCode);

        // Malta bayraklı ALLEGRI raporunu görür ama idari karar veremez
        await AssignAllegriVerifierAsync(sirket, dogrulayici);
        var own = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9127459", regime = "Mrv", period = 2023 });
        Assert.Equal(HttpStatusCode.Created, own.StatusCode);
        var ownId = J(await own.Content.ReadAsStringAsync()).GetProperty("id").GetString()!;
        (await Tr(sirket, ownId, "Gonder")).EnsureSuccessStatusCode();
        (await Tr(dogrulayici, ownId, "Dogrula")).EnsureSuccessStatusCode();
        (await Tr(sirket, ownId, "IdareyeSun")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await malta.GetAsync($"/api/emission-reports/{ownId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Tr(malta, ownId, "IdariKararVer")).StatusCode);

        // İdare (ülkesiz Yetkili İdare) görmeye ve karar vermeye devam eder
        Assert.Equal(HttpStatusCode.OK, (await idare.GetAsync($"/api/emission-reports/{id}")).StatusCode);
        Assert.Equal("IdariKararVerildi", J(await (await Tr(idare, id, "IdariKararVer")).Content.ReadAsStringAsync()).GetProperty("status").GetString());
    }

    /// <summary>H45: ulusal Yetkili İdarenin ülkesi (Türkiye) için bayrak devleti başvurusu kabul edilmez.</summary>
    [Fact]
    public async Task H45_flag_state_registration_for_authority_country_is_rejected()
    {
        var c = factory.CreateClient();
        var reg = await c.PostAsJsonAsync("/api/registration", new
        {
            name = "TR", email = "trflag@flag.example", retypeEmail = "trflag@flag.example", registeringAs = "Flag State",
            telephone = "123456", address = "Street 1", city = "Ankara", country = "Türkiye", notRobot = true,
        });
        Assert.Equal(HttpStatusCode.Conflict, reg.StatusCode);
        Assert.Contains("Administering Authority", J(await reg.Content.ReadAsStringAsync()).GetProperty("message").GetString());
    }

    /// <summary>H2: canlı ortamda (SMTP olsun olmasın) şifre sıfırlama bağlantısı ve kullanıcı adı yanıtta asla dönmez.</summary>
    [Fact]
    public async Task H2_production_never_returns_reset_link_or_username()
    {
        factory.CreateClient();   // geliştirme başlangıcı: göç + tohum
        var prod = factory.WithWebHostBuilder(b => b.UseEnvironment("Production")).CreateClient();

        var reset = await prod.PostAsJsonAsync("/api/auth/forgot-password", new { login = "digersirket" });
        reset.EnsureSuccessStatusCode();
        Assert.Equal(JsonValueKind.Null, J(await reset.Content.ReadAsStringAsync()).GetProperty("resetLink").ValueKind);

        var name = await prod.PostAsJsonAsync("/api/auth/forgot-username", new { email = "digersirket@mrv.local" });
        name.EnsureSuccessStatusCode();
        Assert.Equal(JsonValueKind.Null, J(await name.Content.ReadAsStringAsync()).GetProperty("username").ValueKind);

        // B11: canlıda e-posta sunucusu yoksa kayıt "başarılı, e-postanızı kontrol edin" demez (gerçek gönderici ile)
        var prodMail = factory.WithWebHostBuilder(b => b.UseEnvironment("Production")
            .ConfigureServices(s => s.AddScoped<MrvTr.Infrastructure.Email.EmailSender>())).CreateClient();
        var reg = await prodMail.PostAsJsonAsync("/api/registration", new
        {
            name = "Prod", email = "prod@example.com", retypeEmail = "prod@example.com", registeringAs = "Company",
            telephone = "123456", address = "Street 1", city = "City", country = "Malta", notRobot = true,
        });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, reg.StatusCode);
    }

    /// <summary>H35: idarenin oluşturduğu kullanıcı profilinde ülke olsa da bayrak devleti sayılmaz; bayrak devleti kurumun ülkesine bağlıdır.</summary>
    [Fact]
    public async Task H35_user_created_by_authority_is_not_a_flag_state()
    {
        var idare = await LoginAsync("idare");
        Assert.False(J(await idare.GetStringAsync("/api/auth/me")).GetProperty("flagState").GetBoolean());
        (await idare.PostAsJsonAsync("/api/config/users", new
        {
            userName = "h35.user", fullName = "H35 User", password = "Gecici!123", email = "h35.user@example.com",
            telephone = "123456", address = "Street 1", city = "Ankara", country = "Türkiye",
        })).EnsureSuccessStatusCode();
        var u = factory.CreateClient();
        (await u.PostAsJsonAsync("/api/auth/login", new { username = "h35.user", password = "Gecici!123" })).EnsureSuccessStatusCode();
        var me = J(await u.GetStringAsync("/api/auth/me"));
        Assert.Equal("YetkiliIdare", me.GetProperty("workspace").GetString());
        Assert.False(me.GetProperty("flagState").GetBoolean());

        var flag = await FlagState("h35flag", "Spain");
        Assert.True(J(await flag.GetStringAsync("/api/auth/me")).GetProperty("flagState").GetBoolean());
    }

    /// <summary>H45: aynı ülke için ikinci bayrak devleti başvurusu, ilk başvuru henüz etkinleşmemişken de reddedilir.</summary>
    [Fact]
    public async Task H45_second_flag_state_for_same_country_rejected_while_first_is_pending()
    {
        object Reg(string email) => new
        {
            name = "Greek Flag", email, retypeEmail = email, registeringAs = "Flag State", telephone = "123456",
            address = "Street 1", city = "Athens", country = "Greece", notRobot = true,
        };
        var c = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Created, (await c.PostAsJsonAsync("/api/registration", Reg("gr1@flag.example"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsJsonAsync("/api/registration", Reg("gr2@flag.example"))).StatusCode);
        // aynı kişi başvurusunu yenileyebilir (eski bağlantı geçersiz olur)
        Assert.Equal(HttpStatusCode.Created, (await c.PostAsJsonAsync("/api/registration", Reg("gr1@flag.example"))).StatusCode);
    }

    /// <summary>B18: akreditasyonu askıya alınan doğrulayıcı atandığı geminin raporunu görmez; yeniden Accredited olunca görür.</summary>
    [Fact]
    public async Task B18_suspended_verifier_loses_visibility()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var admin = await LoginAsync("sistem");
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2022 });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var id = J(await create.Content.ReadAsStringAsync()).GetProperty("id").GetString()!;
        (await Tr(sirket, id, "Gonder")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await dogrulayici.GetAsync($"/api/emission-reports/{id}")).StatusCode);

        var accId = J(await admin.GetStringAsync("/api/admin/accreditations")).GetProperty("accreditations").EnumerateArray()
            .First(a => a.GetProperty("number").GetString() == "AB-0343-DOG").GetProperty("id").GetString();
        try
        {
            (await admin.PutAsJsonAsync($"/api/admin/accreditations/{accId}/status", new { status = "Suspended" })).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.NotFound, (await dogrulayici.GetAsync($"/api/emission-reports/{id}")).StatusCode);
            Assert.DoesNotContain(J(await dogrulayici.GetStringAsync("/api/emission-reports")).GetProperty("reports").EnumerateArray(),
                r => r.GetProperty("id").GetString() == id);
            // gemi listesi (My Fleet) de boşalır
            Assert.Empty(J(await dogrulayici.GetStringAsync("/api/ships")).GetProperty("ships").EnumerateArray());
        }
        finally
        {
            (await admin.PutAsJsonAsync($"/api/admin/accreditations/{accId}/status", new { status = "Accredited" })).EnsureSuccessStatusCode();
        }
        Assert.Equal(HttpStatusCode.OK, (await dogrulayici.GetAsync($"/api/emission-reports/{id}")).StatusCode);
    }

    /// <summary>H71: başka şirketin raporunda işlem denemesi 404 döner ve o raporun geçmişine yazılmaz.</summary>
    [Fact]
    public async Task H71_foreign_transition_attempt_is_not_written_to_other_companys_history()
    {
        var sirket = await LoginAsync("sirket");
        var diger = await LoginAsync("digersirket");
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2021 });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var id = J(await create.Content.ReadAsStringAsync()).GetProperty("id").GetString()!;
        int Events(JsonElement r) => r.GetProperty("events").GetArrayLength();
        var before = Events(J(await sirket.GetStringAsync($"/api/emission-reports/{id}")));

        Assert.Equal(HttpStatusCode.NotFound, (await Tr(diger, id, "Gonder")).StatusCode);
        Assert.Equal(before, Events(J(await sirket.GetStringAsync($"/api/emission-reports/{id}"))));
    }

    /// <summary>H46: sistem yöneticisi bekleyen başvuruyu reddeder (ülke yeniden açılır); onaylı hesabı askıya alır ve yeniden etkinleştirir.</summary>
    [Fact]
    public async Task H46_admin_can_reject_application_and_suspend_reactivate_account()
    {
        var admin = await LoginAsync("sistem");
        string IdOf(string user) => J(admin.GetStringAsync("/api/admin/flag-states").Result).GetProperty("flagStates").EnumerateArray()
            .First(x => x.GetProperty("userName").GetString() == user).GetProperty("id").GetString()!;
        async Task Register(string user, string country)
        {
            var c = factory.CreateClient();
            var email = user + "@flag.example";
            var reg = await c.PostAsJsonAsync("/api/registration", new { name = user, email, retypeEmail = email, registeringAs = "Flag State",
                telephone = "123456", address = "Street 1", city = "City", country, notRobot = true });
            Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
            var link = J(await reg.Content.ReadAsStringAsync()).GetProperty("activationLink").GetString()!;
            (await c.PostAsJsonAsync("/api/registration/activate", new { token = link[(link.LastIndexOf('/') + 1)..], username = user,
                password = "Deneme!123", retypePassword = "Deneme!123" })).EnsureSuccessStatusCode();
        }

        // ret: bekleyen başvuru silinir, aynı ülke için yeniden başvurulabilir
        await Register("h46itA", "Italy");
        (await admin.PostAsync($"/api/admin/flag-states/{IdOf("h46itA")}/reject", null)).EnsureSuccessStatusCode();
        Assert.DoesNotContain(J(await admin.GetStringAsync("/api/admin/flag-states")).GetProperty("flagStates").EnumerateArray(),
            x => x.GetProperty("userName").GetString() == "h46itA");
        await Register("h46itB", "Italy");
        var id = IdOf("h46itB");
        (await admin.PostAsync($"/api/admin/flag-states/{id}/confirm", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/admin/flag-states/{id}/reject", null)).StatusCode);

        // askıya alma: giriş kapanır, açık oturum veri görmez
        var flag = factory.CreateClient();
        (await flag.PostAsJsonAsync("/api/auth/login", new { username = "h46itB", password = "Deneme!123" })).EnsureSuccessStatusCode();
        (await admin.PostAsync($"/api/admin/flag-states/{id}/suspend", null)).EnsureSuccessStatusCode();
        Assert.Equal(0, J(await flag.GetStringAsync("/api/ships")).GetProperty("count").GetInt32());
        var denied = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { username = "h46itB", password = "Deneme!123" });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Contains("suspended", J(await denied.Content.ReadAsStringAsync()).GetProperty("message").GetString());
        Assert.Equal("Suspended", J(await admin.GetStringAsync("/api/admin/flag-states")).GetProperty("flagStates").EnumerateArray()
            .First(x => x.GetProperty("id").GetString() == id).GetProperty("status").GetString());

        // yeniden etkinleştirme
        (await admin.PostAsync($"/api/admin/flag-states/{id}/reactivate", null)).EnsureSuccessStatusCode();
        (await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { username = "h46itB", password = "Deneme!123" })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await flag.PostAsync($"/api/admin/flag-states/{id}/suspend", null)).StatusCode);   // yalnız sistem yöneticisi
    }

    /// <summary>H48: akreditasyon durumu değişince doğrulayıcıya e-posta gider.</summary>
    [Fact]
    public async Task H48_accreditation_status_change_notifies_verifier()
    {
        var admin = await LoginAsync("sistem");
        var accId = J(await admin.GetStringAsync("/api/admin/accreditations")).GetProperty("accreditations").EnumerateArray()
            .First(a => a.GetProperty("number").GetString() == "AB-0343-DOG").GetProperty("id").GetString();
        try
        {
            (await admin.PutAsJsonAsync($"/api/admin/accreditations/{accId}/status", new { status = "Pending" })).EnsureSuccessStatusCode();
            Assert.Contains(factory.Mail!.Sent, m => m.Subject == "[MRV-TR] Akreditasyon durumu değişti");
        }
        finally
        {
            (await admin.PutAsJsonAsync($"/api/admin/accreditations/{accId}/status", new { status = "Accredited" })).EnsureSuccessStatusCode();
        }
    }

    /// <summary>B20: bayrak devleti kendi bayrağındaki doğrulanmış raporu ve VR/DoC'yi açar (Komisyona sunulmasını beklemeden).</summary>
    [Fact]
    public async Task B20_flag_state_opens_verified_report_and_vr_of_its_flag()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        await AssignAllegriVerifierAsync(sirket, dogrulayici);
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9127459", regime = "Mrv", period = 2024 });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var id = J(await create.Content.ReadAsStringAsync()).GetProperty("id").GetString()!;
        (await Tr(sirket, id, "Gonder")).EnsureSuccessStatusCode();
        (await Tr(dogrulayici, id, "Dogrula")).EnsureSuccessStatusCode();

        var flag = await MaltaFlagState();
        Assert.Equal(HttpStatusCode.OK, (await flag.GetAsync($"/api/emission-reports/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await flag.GetAsync($"/api/emission-reports/{id}/verification-reports")).StatusCode);
        var row = J(await flag.GetStringAsync("/api/ships")).GetProperty("ships").EnumerateArray().First(x => x.GetProperty("imo").GetString() == "9127459");
        Assert.Equal(id, row.GetProperty("reportId").GetString());
        // yalnız görüntüler; doğrulayıcı / şirket işlemi yapamaz
        Assert.Equal(HttpStatusCode.Forbidden, (await Tr(flag, id, "IdareyeSun")).StatusCode);
    }
}
