using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MrvTr.Tests;

/// <summary>THETIS akreditasyon: doğrulayıcı kaydı girer, sistem yöneticisi durumu belirler; Pending/Accredited şirketlere görünür.</summary>
public class AccreditationTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;

    [Fact]
    public async Task Verifier_records_accreditation_and_system_admin_confirms_it()
    {
        var c = factory.CreateClient();
        var reg = await c.PostAsJsonAsync("/api/registration", new
        {
            name = "Vitor Helm", email = "vh@vhv.example", retypeEmail = "vh@vhv.example", registeringAs = "Verifier",
            telephone = "1", address = "a", city = "Lisboa", country = "Portugal", notRobot = true,
        });
        var link = J(await reg.Content.ReadAsStringAsync()).GetProperty("activationLink").GetString()!;
        (await c.PostAsJsonAsync("/api/registration/activate", new { token = link[(link.LastIndexOf('/') + 1)..], username = "vhelm.acc",
            password = "Deneme!123", retypePassword = "Deneme!123" })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = "vhelm.acc", password = "Deneme!123" })).EnsureSuccessStatusCode();
        var add = await c.PostAsJsonAsync("/api/config/verifiers", new { number = "451", name = "VH Veritas Portugal", address = "Av. da Liberdade 423",
            city = "Lisboa", country = "Portugal", principalPlaceOfBusiness = "Portugal" });
        var vid = J(await add.Content.ReadAsStringAsync()).GetProperty("id").GetString();
        Assert.True(J(await c.GetStringAsync("/api/auth/me")).GetProperty("accreditationPending").GetBoolean());

        // zorunlu alanlar
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await c.PostAsJsonAsync($"/api/config/verifiers/{vid}/accreditations",
            new { number = "4435DDF", nab = "", active = true, notify = true })).StatusCode);
        var acc = await c.PostAsJsonAsync($"/api/config/verifiers/{vid}/accreditations", new
        {
            number = "4435DDF", nab = "Portuguese National Accreditation Body", accreditationDate = "2017-06-15",
            observations = "Accreditation can be consulted in www.pnacwebsite.pt", active = false, notify = true,
        });
        acc.EnsureSuccessStatusCode();
        var a = J(await acc.Content.ReadAsStringAsync());
        Assert.True(a.GetProperty("active").GetBoolean());              // ilk kayıt her zaman aktif
        Assert.Equal(JsonValueKind.Null, a.GetProperty("status").ValueKind);
        var accId = a.GetProperty("id").GetString();
        Assert.False(J(await c.GetStringAsync("/api/auth/me")).GetProperty("accreditationPending").GetBoolean());

        // şirket henüz göremez (durum yok)
        var company = factory.CreateClient();
        (await company.PostAsJsonAsync("/api/auth/login", new { username = "sirket", password = "Deneme!123" })).EnsureSuccessStatusCode();
        bool Listed(JsonElement r) => r.GetProperty("verifiers").EnumerateArray().Any(v => v.GetProperty("name").GetString() == "VH Veritas Portugal");
        Assert.False(Listed(J(await company.GetStringAsync("/api/fleet/verifiers"))));

        // doğrulayıcı durumu kendisi belirleyemez
        Assert.Equal(HttpStatusCode.Forbidden, (await c.PutAsJsonAsync($"/api/admin/accreditations/{accId}/status", new { status = "Accredited" })).StatusCode);

        var admin = factory.CreateClient();
        (await admin.PostAsJsonAsync("/api/auth/login", new { username = "sistem", password = "Deneme!123" })).EnsureSuccessStatusCode();
        var pending = J(await admin.GetStringAsync("/api/admin/accreditations")).GetProperty("accreditations").EnumerateArray()
            .First(x => x.GetProperty("id").GetString() == accId);
        Assert.NotEqual(JsonValueKind.Null, pending.GetProperty("notifiedAt").ValueKind);

        (await admin.PutAsJsonAsync($"/api/admin/accreditations/{accId}/status", new { status = "Pending" })).EnsureSuccessStatusCode();
        var listed = J(await company.GetStringAsync("/api/fleet/verifiers")).GetProperty("verifiers").EnumerateArray()
            .First(v => v.GetProperty("name").GetString() == "VH Veritas Portugal");
        Assert.Equal("Pending", listed.GetProperty("accreditation").GetString());

        (await admin.PutAsJsonAsync($"/api/admin/accreditations/{accId}/status", new { status = "Accredited" })).EnsureSuccessStatusCode();
        listed = J(await company.GetStringAsync("/api/fleet/verifiers")).GetProperty("verifiers").EnumerateArray()
            .First(v => v.GetProperty("name").GetString() == "VH Veritas Portugal");
        Assert.Equal("Accredited", listed.GetProperty("accreditation").GetString());

        var mine = J(await c.GetStringAsync("/api/config/verifiers")).GetProperty("verifiers")[0];
        Assert.True(mine.GetProperty("accredited").GetBoolean());
        Assert.Equal("Portuguese National Accreditation Body", mine.GetProperty("accreditationBody").GetString());
        var hist = J(await c.GetStringAsync($"/api/config/verifiers/{vid}/accreditations")).GetProperty("accreditations")[0].GetProperty("history");
        Assert.Equal(3, hist.GetArrayLength());
        Assert.Equal("System Admin", hist[0].GetProperty("entity").GetString());
        Assert.Equal("Accredited", hist[0].GetProperty("status").GetString());

        // Withdrawn → şirket listesinden düşer
        (await admin.PutAsJsonAsync($"/api/admin/accreditations/{accId}/status", new { status = "Withdrawn" })).EnsureSuccessStatusCode();
        Assert.False(Listed(J(await company.GetStringAsync("/api/fleet/verifiers"))));
    }
}
