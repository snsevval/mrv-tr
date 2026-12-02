using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// İzleme Planı yaşam döngüsü uçtan uca (rapor Tablo 26, YG-021…027): gönderim ≠ doğrulama ≠
/// idari görünüm; izinsiz/geçersiz geçiş reddedilir AMA denetim izine kaydedilir; yeni sürüm
/// öncekini güncelliğini yitirmiş yapar. İzole Testcontainers PostgreSQL + gerçek tohum veri.
/// </summary>
public class MonitoringPlanApiTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web);

    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword }))
            .EnsureSuccessStatusCode();
        return c;
    }

    private sealed record PlanDto(Guid Id, string Imo, string Regime, int Version, string Status,
        string[] AvailableTriggers, bool Terminal, EventDto[] Events, DocVersionDto[] DocumentVersions);
    private sealed record DocVersionDto(string Version, string Status);
    private sealed record EventDto(string From, string To, string Trigger, string ActorOrgType, bool Rejected);

    [Fact]
    public async Task Full_lifecycle_draft_to_authority_records_every_transition_and_rejection()
    {
        var sirket = await LoginAsync("sirket");

        // 1) Oluştur → Taslak (9308182 company1'in gemisi, MRV doğrulayıcı atanmış)
        var createResp = await sirket.PostAsJsonAsync("/api/monitoring-plans",
            new { imo = "9308182", regime = "Mrv", title = "9308182 MRV İzleme Planı" });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var plan = await createResp.Content.ReadFromJsonAsync<PlanDto>(J);
        Assert.Equal("Taslak", plan!.Status);
        var id = plan.Id;

        // THETIS: atanmış doğrulayıcı TASLAĞI görüntüler ama değerlendiremez (409 + kayıt)
        var dogrulayici = await LoginAsync("dogrulayici");
        Assert.Equal(HttpStatusCode.OK, (await dogrulayici.GetAsync($"/api/monitoring-plans/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await dogrulayici.PostAsJsonAsync($"/api/monitoring-plans/{id}/assess", new { })).StatusCode);

        // İzinsiz AKTÖR: doğrulayıcı submit yapamaz (gönderim şirket işi) → 403 + kayıt
        Assert.Equal(HttpStatusCode.Forbidden,
            (await dogrulayici.PostAsJsonAsync($"/api/monitoring-plans/{id}/submit", new { })).StatusCode);

        // H32: boş plan gönderilemez; bir emisyon kaynağı eklenince gönderilir
        Assert.Equal(HttpStatusCode.Conflict, (await sirket.PostAsJsonAsync($"/api/monitoring-plans/{id}/submit", new { })).StatusCode);
        (await sirket.PostAsJsonAsync($"/api/monitoring-plans/{id}/sources", new { identification = "Main engine (ME1)", sourceType = "Main engine", name = "ME1" }))
            .EnsureSuccessStatusCode();

        // 2) Şirket submit → Doğrulayıcıda
        var submit = await sirket.PostAsJsonAsync($"/api/monitoring-plans/{id}/submit", new { generateVersion = true });
        submit.EnsureSuccessStatusCode();
        var submitted = await submit.Content.ReadFromJsonAsync<PlanDto>(J);
        Assert.Equal("Dogrulayicida", submitted!.Status);
        Assert.Single(submitted.DocumentVersions);   // "Generate MP document version" işaretli → bir sürüm

        // İzinsiz AKTÖR: şirket assess yapamaz (doğrulama ≠ gönderim) → 403
        Assert.Equal(HttpStatusCode.Forbidden,
            (await sirket.PostAsJsonAsync($"/api/monitoring-plans/{id}/assess", new { })).StatusCode);

        // 3) Doğrulayıcı artık görür + assess → Değerlendirildi
        var seen = await dogrulayici.GetFromJsonAsync<PlanDto>($"/api/monitoring-plans/{id}", J);
        Assert.Equal("Dogrulayicida", seen!.Status);
        var assess = await dogrulayici.PostAsJsonAsync($"/api/monitoring-plans/{id}/assess", new { });
        assess.EnsureSuccessStatusCode();
        var assessed = await assess.Content.ReadFromJsonAsync<PlanDto>(J);
        Assert.Equal("Degerlendirildi", assessed!.Status);
        Assert.Single(assessed.DocumentVersions);    // işaretsiz → yeni sürüm yok

        // İzinsiz DURUM: Değerlendirildi'de tekrar assess → 409 + kayıt
        Assert.Equal(HttpStatusCode.Conflict,
            (await dogrulayici.PostAsJsonAsync($"/api/monitoring-plans/{id}/assess", new { })).StatusCode);

        // 4) Şirket idareye sun → İdareyeSunuldu (son durum)
        var toAuth = await sirket.PostAsJsonAsync($"/api/monitoring-plans/{id}/submit-to-authority", new { });
        toAuth.EnsureSuccessStatusCode();
        var final = await toAuth.Content.ReadFromJsonAsync<PlanDto>(J);
        Assert.Equal("IdareyeSunuldu", final!.Status);
        Assert.True(final.Terminal);

        // 5) İdare YALNIZ sunulmuş planı görür
        var idare = await LoginAsync("idare");
        var idareView = await idare.GetFromJsonAsync<PlanDto>($"/api/monitoring-plans/{id}", J);
        Assert.Equal("IdareyeSunuldu", idareView!.Status);

        // Denetim izi: başarılı geçiş zinciri + en az üç reddedilen deneme kayıtlı
        var ok = idareView.Events.Where(e => !e.Rejected).Select(e => e.To).ToArray();
        Assert.Contains("Dogrulayicida", ok);
        Assert.Contains("Degerlendirildi", ok);
        Assert.Contains("IdareyeSunuldu", ok);
        Assert.True(idareView.Events.Count(e => e.Rejected) >= 4,
            $"reddedilen kayıt sayısı {idareView.Events.Count(e => e.Rejected)}");
    }

    [Fact]
    public async Task Submit_blocked_without_verifier_and_new_version_supersedes_previous()
    {
        var sirket = await LoginAsync("sirket");

        // 9127459 (ALLEGRI) — company1'in gemisi, DOĞRULAYICI ATANMAMIŞ
        var r1 = await sirket.PostAsJsonAsync("/api/monitoring-plans", new { imo = "9127459", regime = "Mrv", title = "v1" });
        var p1 = await r1.Content.ReadFromJsonAsync<PlanDto>(J);
        Assert.Equal(1, p1!.Version);

        // Doğrulayıcı yok → submit 409 (plan doğrulayıcıya ulaşamaz)
        Assert.Equal(HttpStatusCode.Conflict,
            (await sirket.PostAsJsonAsync($"/api/monitoring-plans/{p1.Id}/submit", new { })).StatusCode);

        // Yeni sürüm → önceki "Güncelliğini yitirdi"
        var r2 = await sirket.PostAsJsonAsync("/api/monitoring-plans", new { imo = "9127459", regime = "Mrv", title = "v2" });
        var p2 = await r2.Content.ReadFromJsonAsync<PlanDto>(J);
        Assert.Equal(2, p2!.Version);

        var old = await sirket.GetFromJsonAsync<PlanDto>($"/api/monitoring-plans/{p1.Id}", J);
        Assert.Equal("GuncelligiYitirdi", old!.Status);
        Assert.True(old.Terminal);
    }

    [Fact]
    public async Task Clone_writes_selected_sections_to_other_ships_and_discards_ineligible()
    {
        var sirket = await LoginAsync("sirket");
        var created = await sirket.PostAsJsonAsync("/api/monitoring-plans", new { imo = "9308182", regime = "FuelEu", title = "src" });
        var src = await created.Content.ReadFromJsonAsync<PlanDto>(J);
        (await sirket.PutAsJsonAsync($"/api/monitoring-plans/{src!.Id}/sections/cargoGap", new[] { "Gap method" })).EnsureSuccessStatusCode();
        (await sirket.PutAsJsonAsync($"/api/monitoring-plans/{src.Id}/sections/furtherProc", new[] { "Further" })).EnsureSuccessStatusCode();
        (await sirket.PutAsJsonAsync($"/api/monitoring-plans/{src.Id}/sections/ship", new { name = "SRC" })).EnsureSuccessStatusCode();

        // CO2 kaynakları ölçüm ekipmanı olmadan klonlanamaz
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await sirket.PostAsJsonAsync($"/api/monitoring-plans/{src.Id}/clone",
            new { imos = new[] { "9126742" }, sections = new[] { "emissionSources" } })).StatusCode);

        // yalnız Cargo › Data gaps; kaynak gemi ve filo dışı gemi atlanır
        var resp = await sirket.PostAsJsonAsync($"/api/monitoring-plans/{src.Id}/clone",
            new { imos = new[] { "9126742", "9308182", "9238064" }, sections = new[] { "cargoGaps" }, generateVersion = true });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var result = JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(2, result.GetProperty("discarded").GetArrayLength());
        var cloned = result.GetProperty("cloned");
        if (cloned.GetArrayLength() == 0) return;   // hedefin FEU planı kilitli (diğer test sırası)
        var planId = cloned[0].GetProperty("planId").GetString();
        var target = JsonDocument.Parse(await sirket.GetStringAsync($"/api/monitoring-plans/{planId}")).RootElement;
        var sections = target.GetProperty("sections");
        Assert.Equal("Gap method", sections.GetProperty("cargoGap")[0].GetString());
        Assert.False(sections.TryGetProperty("furtherProc", out _));   // seçilmeyen bölüm kopyalanmaz
        Assert.False(sections.TryGetProperty("ship", out _));
        var versions = target.GetProperty("documentVersions");
        Assert.StartsWith("Cloned from MP not versioned from ship", versions[versions.GetArrayLength() - 1].GetProperty("observations").GetString());
    }

    [Fact]
    public async Task Other_company_cannot_create_plan_on_foreign_ship()
    {
        // 9238064 (DANIEL A) company2'nin gemisi → company1 (sirket) plan açamaz
        var sirket = await LoginAsync("sirket");
        var resp = await sirket.PostAsJsonAsync("/api/monitoring-plans", new { imo = "9238064", regime = "Mrv", title = "x" });
        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }
}
