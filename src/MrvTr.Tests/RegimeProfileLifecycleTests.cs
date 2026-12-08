using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// Kural profili sürümünün yaşam döngüsü (rapor Ek A.5.4): taslak (yürürlüktekinden kopya) → düzenleme (yalnız desteklenen
/// parametreler) → onaya gönderme → hazırlayandan farklı sistem yöneticisi onaylar / reddeder; onaylı sürüm değişmez; aynı tarihte
/// iki sürüm yürürlükte olamaz; karşılaştırma ve etki listesi; yeni sürüm yalnız kendi tarihinden sonraki faaliyetlere uygulanır.
/// </summary>
public class RegimeProfileLifecycleTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    /// <summary>İkinci sistem yöneticisi (onaylayan).</summary>
    private async Task<HttpClient> SecondAdminAsync()
    {
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            if (await users.FindByNameAsync("sistem2") is null)
            {
                var first = await users.FindByNameAsync("sistem");
                (await users.CreateAsync(new ApplicationUser
                {
                    UserName = "sistem2", Email = "sistem2@example.com", EmailConfirmed = true, FullName = "İkinci Sistem Yöneticisi",
                    OrganizationId = first!.OrganizationId, Role = first.Role,
                }, DbSeeder.DefaultPassword)).Succeeded.ToString();
            }
        }
        return await LoginAsync("sistem2");
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r)
    {
        var text = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode} {text}");
        return JsonDocument.Parse(text).RootElement;
    }

    private static async Task<string> Message(HttpResponseMessage r, HttpStatusCode expected)
    {
        var text = await r.Content.ReadAsStringAsync();
        Assert.True(r.StatusCode == expected, $"{(int)r.StatusCode} {text}");
        return JsonDocument.Parse(text).RootElement.GetProperty("message").GetString()!;
    }

    [Fact]
    public async Task A_rule_version_needs_a_second_administrator_and_applies_only_from_its_date()
    {
        var sistem = await LoginAsync("sistem");
        var sirket = await LoginAsync("sirket");
        var second = await SecondAdminAsync();

        // şirket taslak açamaz; sistem yöneticisi açar (yürürlükteki ETS sürümünün kopyası)
        Assert.Equal(HttpStatusCode.Forbidden, (await sirket.PostAsJsonAsync("/api/admin/regime-profiles", new { regime = "Ets" })).StatusCode);
        var draft = await Json(await sistem.PostAsJsonAsync("/api/admin/regime-profiles", new { regime = "Ets" }));
        var id = draft.GetProperty("profile").GetProperty("id").GetString();
        Assert.Equal(("Draft", true), (draft.GetProperty("profile").GetProperty("state").GetString(), draft.GetProperty("canEdit").GetBoolean()));
        var parameters = draft.GetProperty("parameters");
        Assert.Equal(0.5m, parameters.GetProperty("coverage").GetProperty("non-EU→EU").GetDecimal());
        // taslak yalnız sistem yönetimine görünür
        Assert.DoesNotContain((await Json(await sirket.GetAsync("/api/regime-profiles"))).GetProperty("profiles").EnumerateArray(),
            p => p.GetProperty("id").GetString() == id);
        Assert.Equal(HttpStatusCode.NotFound, (await sirket.GetAsync($"/api/regime-profiles/{id}")).StatusCode);

        // düzenleme: yalnız desteklenen parametreler, izinli aralıkta
        var edited = JsonSerializer.Deserialize<Dictionary<string, object?>>(parameters.GetRawText())!;
        var coverage = JsonSerializer.Deserialize<Dictionary<string, decimal>>(parameters.GetProperty("coverage").GetRawText())!;
        coverage["non-EU→EU"] = 1m;
        edited["coverage"] = coverage;
        object Update(object p) => new { ruleVersion = "ETS-2031.1", validFrom = "2031-01-01", legalBasis = "Örnek değer (test)", parameters = p };
        var badCoverage = new Dictionary<string, decimal>(coverage) { ["EU–EU"] = 1.5m };
        Assert.Contains("between 0 and 1", await Message(await sistem.PutAsJsonAsync($"/api/admin/regime-profiles/{id}",
            Update(new Dictionary<string, object?>(edited) { ["coverage"] = badCoverage })), HttpStatusCode.UnprocessableEntity));
        var fuels = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(parameters.GetProperty("fuels").GetRawText())!;
        fuels["Ammonia"] = fuels["HFO"];
        Assert.Contains("defined by the software", await Message(await sistem.PutAsJsonAsync($"/api/admin/regime-profiles/{id}",
            Update(new Dictionary<string, object?>(edited) { ["fuels"] = fuels })), HttpStatusCode.UnprocessableEntity));
        // başka yönetici hazırlayanın taslağını düzenleyemez
        Assert.Equal(HttpStatusCode.Forbidden, (await second.PutAsJsonAsync($"/api/admin/regime-profiles/{id}", Update(edited))).StatusCode);
        await Json(await sistem.PutAsJsonAsync($"/api/admin/regime-profiles/{id}", Update(edited)));

        // onaya gönderilir; hazırlayan kendi sürümünü onaylayamaz
        await Json(await sistem.PostAsync($"/api/admin/regime-profiles/{id}/submit", null));
        Assert.Contains("cannot approve", await Message(await sistem.PostAsync($"/api/admin/regime-profiles/{id}/approve", null), HttpStatusCode.Forbidden));
        Assert.Equal(HttpStatusCode.Conflict, (await sistem.PutAsJsonAsync($"/api/admin/regime-profiles/{id}", Update(edited))).StatusCode);

        // onaylayan karşılaştırmayı ve etki listesini görür
        var diff = await Json(await second.GetAsync($"/api/admin/regime-profiles/{id}/diff"));
        var changes = diff.GetProperty("changes").EnumerateArray().ToDictionary(c => c.GetProperty("parameter").GetString()!, c => c.GetProperty("new").GetString());
        Assert.Equal("1", changes["coverage.non-EU→EU"]);
        Assert.Equal("2031-01-01", changes["validFrom"]);
        Assert.False(changes.ContainsKey("coverage.EU–EU"));   // yalnız değişenler
        var impact = await Json(await second.GetAsync($"/api/admin/regime-profiles/{id}/impact"));
        Assert.True(impact.GetProperty("voyages").GetInt32() >= 0);

        var approved = await Json(await second.PostAsync($"/api/admin/regime-profiles/{id}/approve", null));
        Assert.Equal(("Scheduled", "sistem", "sistem2"), (approved.GetProperty("profile").GetProperty("state").GetString(),
            approved.GetProperty("profile").GetProperty("preparedBy").GetString(), approved.GetProperty("profile").GetProperty("approvedBy").GetString()));
        // onaylı sürüm değiştirilemez: yeni sürüm açılır
        Assert.Equal("record_locked", JsonDocument.Parse(await (await sistem.PutAsJsonAsync($"/api/admin/regime-profiles/{id}", Update(edited)))
            .Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString());

        // aynı tarihte ikinci sürüm yürürlüğe giremez; reddetmek gerekçe ister
        var other = (await Json(await sistem.PostAsJsonAsync("/api/admin/regime-profiles", new { regime = "Ets" }))).GetProperty("profile").GetProperty("id").GetString();
        await Json(await sistem.PutAsJsonAsync($"/api/admin/regime-profiles/{other}", new { ruleVersion = "ETS-2031.2", validFrom = "2031-01-01" }));
        await Json(await sistem.PostAsync($"/api/admin/regime-profiles/{other}/submit", null));
        Assert.Contains("only one version can be in force", await Message(await second.PostAsync($"/api/admin/regime-profiles/{other}/approve", null), HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await second.PostAsJsonAsync($"/api/admin/regime-profiles/{other}/reject", new { reason = "" })).StatusCode);
        var rejected = await Json(await second.PostAsJsonAsync($"/api/admin/regime-profiles/{other}/reject", new { reason = "Tarih çakışıyor" }));
        Assert.Equal(("Rejected", "Tarih çakışıyor"), (rejected.GetProperty("profile").GetProperty("state").GetString(),
            rejected.GetProperty("profile").GetProperty("rejectReason").GetString()));

        // yeni sürüm yalnız kendi tarihinden sonraki seferlere uygulanır (AB dışından AB'ye %100)
        async Task<decimal> Ets(string date)
        {
            var r = await Json(await sirket.PostAsJsonAsync("/api/fleet/ships/9308182/voyages", new
            {
                departurePort = "BRSSZ", arrivalPort = "NLRTM", departureDate = date, arrivalDate = date, distanceNm = 5000, seaHours = 400,
                etsYear = 0, iceClass = false, fuels = new[] { new { fuelKey = "HFO", mass = 100m } },
            }));
            return r.GetProperty("records").EnumerateArray().Single(x => x.GetProperty("regime").GetString() == "Ets").GetProperty("total").GetDecimal();
        }
        Assert.Equal(2 * await Ets("2030-12-31"), await Ets("2031-01-02"));
        // şirket onaylı sürümü görür (okuma herkese açık)
        Assert.Contains((await Json(await sirket.GetAsync("/api/regime-profiles?regime=Ets"))).GetProperty("profiles").EnumerateArray(),
            p => p.GetProperty("ruleVersion").GetString() == "ETS-2031.1" && p.GetProperty("state").GetString() == "Scheduled");
    }
}
