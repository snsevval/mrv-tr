using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace MrvTr.Tests;

/// <summary>Config › Companies ve belgeler sunucuda: başka oturumdan / bilgisayardan da görünür, hesaplar arası erişim yok.</summary>
public class ConfigCompaniesTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;
    private async Task<HttpClient> Login(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = "Deneme!123" })).EnsureSuccessStatusCode();
        return c;
    }
    private static object Company(string name) => new
    {
        nature = "ISM Company", number = "5428562", name, address = "Av. do Sol Posto 34", city = "Lisbon", country = "Portugal", ppb = "Europe",
        contact = new { name = "Carl Thorn", phone = "213224125", email = "carl@example.com" },
    };

    [Fact]
    public async Task Companies_and_documents_are_stored_on_the_server_per_account()
    {
        var a = await Login("sirket");
        var created = J(await (await a.PostAsJsonAsync("/api/config/companies", Company("Mike Wood Shipping"))).EnsureSuccessStatusCode().Content.ReadAsStringAsync());
        var reff = created.GetProperty("id").GetString()!;
        Assert.Equal("101", reff);
        Assert.Equal("Carl Thorn", created.GetProperty("contact").GetProperty("name").GetString());

        // aynı hesabın başka oturumu (başka bilgisayar) aynı kaydı görür
        var a2 = await Login("sirket");
        var list = J(await a2.GetStringAsync("/api/config/companies")).GetProperty("companies").EnumerateArray().ToList();
        Assert.Contains(list, c => c.GetProperty("name").GetString() == "Mike Wood Shipping");

        // başka şirket hesabı görmez
        var other = await Login("digersirket");
        Assert.DoesNotContain(J(await other.GetStringAsync("/api/config/companies")).GetProperty("companies").EnumerateArray(),
            c => c.GetProperty("name").GetString() == "Mike Wood Shipping");
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/api/config/companies/{reff}", Company("Hacked"))).StatusCode);

        // belge yükle → başka oturumdan indir
        using var form = new MultipartFormDataContent { { new StringContent("company"), "ownerType" }, { new StringContent(reff), "owner" } };
        var file = new ByteArrayContent("certificate"u8.ToArray()); file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(file, "file", "ism-doc.txt");
        var doc = J(await (await a.PostAsync("/api/documents", form)).EnsureSuccessStatusCode().Content.ReadAsStringAsync());
        var docs = J(await a2.GetStringAsync($"/api/documents?ownerType=company&owner={reff}")).GetProperty("documents");
        Assert.Equal("ism-doc.txt", docs[0].GetProperty("name").GetString());
        Assert.Equal("certificate", await a2.GetStringAsync($"/api/documents/{doc.GetProperty("id").GetString()}"));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/documents/{doc.GetProperty("id").GetString()}")).StatusCode);

        // tarayıcıdan aktarım: Company ID korunur, aynı ad tekrar eklenmez
        var imp = J(await (await a.PostAsJsonAsync("/api/config/companies/import", new object[]
        {
            new { @ref = "205", nature = "Shipowner", name = "Old Browser Co", address = "x", city = "y", country = "Malta" },
            new { @ref = "999", nature = "ISM Company", name = "Mike Wood Shipping", address = "x", city = "y", country = "Malta" },
        })).EnsureSuccessStatusCode().Content.ReadAsStringAsync());
        Assert.Equal(1, imp.GetProperty("added").GetInt32());
        Assert.Contains(J(await a.GetStringAsync("/api/config/companies")).GetProperty("companies").EnumerateArray(), c => c.GetProperty("id").GetString() == "205");

        // sil → belgeleri de silinir
        (await a.DeleteAsync($"/api/config/companies/{reff}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await a.GetAsync($"/api/documents/{doc.GetProperty("id").GetString()}")).StatusCode);
    }
}
