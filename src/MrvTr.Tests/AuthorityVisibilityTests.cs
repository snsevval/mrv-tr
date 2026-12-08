using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// Yetkili (ulusal) idarenin görünürlüğü (rapor Tablo 42, Böl.16.8, YG-068–071): idare yalnız kendisine SUNULMUŞ rapor ya da plan
/// bulunan gemiyi görür. Karara bağlanmış ve sonradan yeni revizyona geçmiş raporun sunulmuş revizyonlarını görmeye devam eder;
/// şirketin hazırladığı yeni revizyonun içeriği ve olayları ona sunulana kadar görünmez. Görüntüleme ≠ karar.
/// </summary>
public class AuthorityVisibilityTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private async Task<HttpClient> LoginAsync(string username)
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;

    private static async Task<JsonElement> Tr(HttpClient c, string id, string trigger)
    {
        var r = await c.PostAsJsonAsync($"/api/emission-reports/{id}/transition", new { trigger, note = "Test" });
        Assert.True(r.IsSuccessStatusCode, $"{trigger}: {await r.Content.ReadAsStringAsync()}");
        return await Json(r);
    }

    private static async Task<List<string?>> ShipImos(HttpClient c) =>
        (await Json(await c.GetAsync("/api/ships"))).GetProperty("ships").EnumerateArray().Select(s => s.GetProperty("imo").GetString()).ToList();

    [Fact]
    public async Task The_authority_sees_only_ships_with_documents_submitted_to_it_and_keeps_seeing_the_submitted_revisions()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var idare = await LoginAsync("idare");
        Assert.DoesNotContain("9126742", await ShipImos(idare));   // tohumda bu gemi için idareye sunulmuş belge yok

        var created = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2024 });
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());
        var id = (await Json(created)).GetProperty("id").GetString()!;
        await Tr(sirket, id, "Gonder");
        await Tr(dogrulayici, id, "Dogrula");
        Assert.DoesNotContain("9126742", await ShipImos(idare));                         // doğrulanmış ama idareye sunulmamış
        Assert.Equal(HttpStatusCode.NotFound, (await idare.GetAsync($"/api/emission-reports/{id}")).StatusCode);

        // idareye sunuldu: gemi ve rapor görünür, karar düğmeleri açık
        await Tr(sirket, id, "IdareyeSun");
        var ships = (await Json(await idare.GetAsync("/api/ships"))).GetProperty("ships").EnumerateArray().ToList();
        var ship = ships.Single(s => s.GetProperty("imo").GetString() == "9126742");
        Assert.Equal(id, ship.GetProperty("reportId").GetString());
        Assert.Equal("IdareyeSunuldu", ship.GetProperty("erStatus").GetString());
        var submitted = await Json(await idare.GetAsync($"/api/emission-reports/{id}"));
        var submittedTotal = submitted.GetProperty("total").GetDecimal();
        Assert.Contains("IdariKararVer", submitted.GetProperty("availableTriggers").EnumerateArray().Select(t => t.GetString()));
        Assert.Equal(JsonValueKind.Null, submitted.GetProperty("notice").ValueKind);

        // karar verildi; şirket karar sonrası düzeltmeyle yeni revizyon açar ve içeriği değiştirir
        await Tr(idare, id, "IdariKararVer");
        var reopened = await Tr(sirket, id, "KararSonrasiDuzelt");
        Assert.Equal("Taslak", reopened.GetProperty("status").GetString());
        var added = await sirket.PostAsJsonAsync($"/api/emission-reports/{id}/equipment", new { name = "New revision device", appliedTo = "Tanks", technicalDescription = "x" });
        Assert.True(added.IsSuccessStatusCode, await added.Content.ReadAsStringAsync());
        var gonder2 = await Tr(sirket, id, "Gonder");
        var rev2EventId = gonder2.GetProperty("events").EnumerateArray().Last(e => e.GetProperty("trigger").GetString() == "Gonder").GetProperty("id").GetString();

        // idare: gemi ve rapor görünmeye devam eder; yeni revizyonun içeriği / olayları görünmez, karar düğmesi yok
        Assert.Contains("9126742", await ShipImos(idare));
        var view = await Json(await idare.GetAsync($"/api/emission-reports/{id}"));
        Assert.Equal("Gonderildi", view.GetProperty("status").GetString());
        Assert.StartsWith("The company is preparing revision 2 of this report.", view.GetProperty("notice").GetString());
        Assert.Equal(0, view.GetProperty("equipment").GetArrayLength());
        Assert.Equal(submittedTotal, view.GetProperty("total").GetDecimal());
        Assert.Equal(0, view.GetProperty("availableTriggers").GetArrayLength());
        var events = view.GetProperty("events").EnumerateArray().ToList();
        Assert.Contains(events, e => e.GetProperty("trigger").GetString() == "IdariKararVer");
        Assert.Contains(events, e => e.GetProperty("trigger").GetString() == "KararSonrasiDuzelt");
        Assert.DoesNotContain(events, e => e.GetProperty("id").GetString() == rev2EventId);

        // belge: kendisine sunulmuş son içerik (yeni cihaz yok); yeni revizyonun sürüm içeriği açılmaz
        var document = await idare.GetStringAsync($"/api/emission-reports/{id}/document");
        Assert.DoesNotContain("New revision device", document);
        Assert.Equal(HttpStatusCode.NotFound, (await idare.GetAsync($"/api/emission-reports/{id}/versions/{rev2EventId}")).StatusCode);
        var decisionEvent = events.Single(e => e.GetProperty("trigger").GetString() == "IdariKararVer").GetProperty("id").GetString();
        Assert.Equal(HttpStatusCode.OK, (await idare.GetAsync($"/api/emission-reports/{id}/versions/{decisionEvent}")).StatusCode);
        // şirket kendi raporunda yeni revizyonu tam görür
        Assert.Contains("New revision device", await sirket.GetStringAsync($"/api/emission-reports/{id}/document"));
    }

    [Fact]
    public async Task A_ship_whose_monitoring_plan_was_submitted_to_the_authority_is_visible()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var idare = await LoginAsync("idare");
        var created = await sirket.PostAsJsonAsync("/api/monitoring-plans", new { imo = "9308182", regime = "Mrv", title = "Plan" });
        var id = (await Json(created)).GetProperty("id").GetString();
        (await sirket.PostAsJsonAsync($"/api/monitoring-plans/{id}/sources", new { identification = "Main engine (ME1)", sourceType = "Main engine", name = "ME1" }))
            .EnsureSuccessStatusCode();
        (await sirket.PostAsJsonAsync($"/api/monitoring-plans/{id}/submit", new { })).EnsureSuccessStatusCode();
        (await dogrulayici.PostAsJsonAsync($"/api/monitoring-plans/{id}/assess", new { })).EnsureSuccessStatusCode();
        Assert.DoesNotContain("9308182", await ShipImos(idare));
        (await sirket.PostAsJsonAsync($"/api/monitoring-plans/{id}/submit-to-authority", new { })).EnsureSuccessStatusCode();
        Assert.Contains("9308182", await ShipImos(idare));
        Assert.Equal(HttpStatusCode.OK, (await idare.GetAsync($"/api/monitoring-plans/{id}")).StatusCode);
    }
}
