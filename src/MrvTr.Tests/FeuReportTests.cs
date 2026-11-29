using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>THETIS "FuelEU Report particulars": dönem 2025+, kısmi raporlamada From/To dönem içinde saklanır.</summary>
public class FeuReportTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Fact]
    public async Task Company_creates_partial_feu_report_and_rejects_invalid_periods()
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = "sirket", password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();

        var early = await c.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "FuelEu", period = 2024 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, early.StatusCode);
        var outside = await c.PostAsJsonAsync("/api/emission-reports",
            new { imo = "9126742", regime = "FuelEu", period = 2025, partialFrom = "2025-03-01", partialTo = "2026-01-10" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, outside.StatusCode);

        var created = await c.PostAsJsonAsync("/api/emission-reports",
            new { imo = "9126742", regime = "FuelEu", period = 2025, partialFrom = "2025-01-01", partialTo = "2025-12-30" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var report = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("FuelEu", report.GetProperty("regime").GetString());
        Assert.Equal("2025-12-30", report.GetProperty("partialTo").GetString());

        var list = JsonDocument.Parse(await c.GetStringAsync("/api/emission-reports")).RootElement.GetProperty("reports");
        Assert.Contains(list.EnumerateArray(), r => r.GetProperty("regime").GetString() == "FuelEu"
            && r.GetProperty("partialFrom").GetString() == "2025-01-01");

        var duplicate = await c.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "FuelEu", period = 2025 });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        // FEU rapor içeriği (Totals düzeltmesi vb.) kaydedilir ve detayda döner
        var id = report.GetProperty("id").GetString();
        var saved = await c.PutAsJsonAsync($"/api/emission-reports/{id}/content", new { totals = new { target = 90 }, derog = new { wind = true } });
        saved.EnsureSuccessStatusCode();
        var detail = JsonDocument.Parse(await c.GetStringAsync($"/api/emission-reports/{id}")).RootElement;
        Assert.Equal(90, detail.GetProperty("content").GetProperty("totals").GetProperty("target").GetInt32());
        var bad = await c.PutAsJsonAsync($"/api/emission-reports/{id}/content", new[] { 1, 2 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);

        // "Generate FEU RP document version": durum değişmeden sürüm olayı + gözlem notu
        var ver = await c.PostAsJsonAsync($"/api/emission-reports/{id}/versions", new { observations = "ilk sürüm" });
        ver.EnsureSuccessStatusCode();
        var after = JsonDocument.Parse(await ver.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Taslak", after.GetProperty("status").GetString());
        Assert.Contains(after.GetProperty("events").EnumerateArray(), e => e.GetProperty("trigger").GetString() == "SurumUretildi"
            && e.GetProperty("note").GetString()!.EndsWith("|ilk sürüm"));
    }
}
