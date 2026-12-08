using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Domain;
using MrvTr.Domain.Emissions;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// Sürümlü mevzuat parametreleri: hesap, kaydın bağlandığı rejim profilinin değerleriyle yapılır ve profil SEFERİN tarihine
/// göre seçilir. Yeni bir profil onaylanınca geçmiş dönemler eski profille kalır; kanıt zinciri (profil ↔ sonuç) tutarlıdır.
/// </summary>
public class RegimeProfileTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Fact]
    public void Calculation_uses_the_given_gwp_values()
    {
        var line = new FuelLine("HFO", 100m, "Not applicable", "EU–EU");
        var ar5 = EmissionCalculator.Mrv(line);
        var custom = EmissionCalculator.Mrv(line, new EmissionCalculator.Gwp(30m, 265m));

        Assert.Equal(ar5.Co2e, EmissionCalculator.Mrv(line, EmissionCalculator.Gwp.Ar5).Co2e);   // varsayılan davranış değişmedi
        Assert.Equal(ar5.Co2e + ar5.Ch4 * 2m, custom.Co2e);                                         // CH₄ GWP 28 → 30
    }

    [Fact]
    public async Task Voyage_is_calculated_with_the_profile_valid_on_its_date()
    {
        Guid v1, v2;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MrvTrDbContext>();
            v1 = (await db.RegimeProfiles.SingleAsync(p => p.Regime == Regime.Mrv && p.Version == 1)).Id;
            var next = new RegimeProfile
            {
                Regime = Regime.Mrv, Version = 2, RuleVersion = "MRV-2026.2", MethodVersion = "EmissionCalculator-1.1", FactorSource = "test",
                GwpCh4 = 30m, GwpN2o = 265m, ValidFrom = new DateOnly(2026, 6, 1), PreparedBy = "a", ApprovedBy = "b", Approved = true,
            };
            db.RegimeProfiles.Add(next);
            await db.SaveChangesAsync();
            v2 = next.Id;
        }

        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = "sirket", password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        object Voyage(string dep, string arr) => new
        {
            departurePort = "TRIST", arrivalPort = "NLRTM", departureDate = dep, arrivalDate = arr, distanceNm = 1000, seaHours = 80,
            etsYear = 2026, iceClass = false, fuels = new[] { new { fuelKey = "HFO", mass = 100m, category = "EU–EU" } },
        };
        (await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages", Voyage("2026-02-25", "2026-03-01"))).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages", Voyage("2026-06-28", "2026-07-01"))).EnsureSuccessStatusCode();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MrvTrDbContext>();
            var records = await db.CalculationRecords.Include(c => c.Voyage)
                .Where(c => c.Regime == Regime.Mrv && c.Voyage.Ship.Imo == "9308182" && c.Voyage.DepartureDate.Year == 2026)
                .ToListAsync();
            var march = records.Single(r => r.Voyage.ArrivalDate == new DateOnly(2026, 3, 1));
            var july = records.Single(r => r.Voyage.ArrivalDate == new DateOnly(2026, 7, 1));
            var line = new[] { new FuelLine("HFO", 100m, "Not applicable", "EU–EU") };

            Assert.Equal(v1, march.RegimeProfileId);   // mart: profil 1 (AR5)
            Assert.Equal(EmissionCalculator.MrvTotalCo2e(line, EmissionCalculator.Gwp.Ar5), march.Total);
            Assert.Equal(v2, july.RegimeProfileId);    // temmuz: profil 2 (CH₄ GWP 30)
            Assert.Equal(EmissionCalculator.MrvTotalCo2e(line, new EmissionCalculator.Gwp(30m, 265m)), july.Total);
            Assert.NotEqual(march.Total, july.Total);
        }
    }

    [Fact]
    public async Task Annual_record_is_calculated_with_the_profile_valid_for_its_period()
    {
        var gwp = new EmissionCalculator.Gwp(31m, 265m);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MrvTrDbContext>();
            foreach (var regime in new[] { Regime.Mrv, Regime.Ets })
                db.RegimeProfiles.Add(new RegimeProfile
                {
                    Regime = regime, Version = 3, RuleVersion = $"{regime}-2027", MethodVersion = "EmissionCalculator-1.1", FactorSource = "test",
                    GwpCh4 = gwp.Ch4, GwpN2o = gwp.N2o, ValidFrom = new DateOnly(2027, 1, 1), PreparedBy = "a", ApprovedBy = "b", Approved = true,
                });
            await db.SaveChangesAsync();
        }

        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = "sirket", password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages", new
        {
            departurePort = "GRPIR", arrivalPort = "NLRTM", departureDate = "2027-03-01", arrivalDate = "2027-03-05", distanceNm = 1000, seaHours = 80,
            etsYear = 2027, iceClass = false, fuels = new[] { new { fuelKey = "HFO", mass = 100m, category = "EU–EU" } },
        })).EnsureSuccessStatusCode();

        var preview = await client.PostAsJsonAsync("/api/fleet/ships/9308182/annual-emissions/preview",
            new { period = 2027, fromDate = "2027-01-01", toDate = "2027-12-31" });
        Assert.True(preview.IsSuccessStatusCode, await preview.Content.ReadAsStringAsync());
        var row = System.Text.Json.JsonDocument.Parse(await preview.Content.ReadAsStringAsync()).RootElement.GetProperty("rows")
            .EnumerateArray().Single(r => r.GetProperty("fuelKey").GetString() == "HFO");

        var line = new FuelLine("HFO", 100m, "Not applicable", "EU–EU");
        var expectedMrv = EmissionCalculator.Mrv(line, gwp);
        Assert.Equal(expectedMrv.Co2e, row.GetProperty("mrv").GetDecimal());   // 2027 kaydı: profil 3 (CH₄ GWP 31), AR5 değil
        Assert.NotEqual(EmissionCalculator.Mrv(line).Co2e, row.GetProperty("mrv").GetDecimal());
        Assert.Equal(EmissionCalculator.EtsBreakdown(expectedMrv, line, 2027, false, gwp).Co2e, row.GetProperty("ets").GetDecimal());
    }

    [Fact]
    public async Task Coverage_rates_come_from_the_profile_and_a_date_without_a_rule_version_is_not_calculated()
    {
        // 2030'den geçerli ETS profili: AB dışından AB'ye deniz bacağı %100 (örnek değer)
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MrvTrDbContext>();
            var parameters = EmissionRules.Default.ToParameters();
            parameters.Coverage["non-EU→EU"] = 1m;
            db.RegimeProfiles.Add(new RegimeProfile
            {
                Regime = Regime.Ets, Version = 7, RuleVersion = "ETS-2030.1", MethodVersion = "EmissionCalculator-1.0", FactorSource = "test",
                ValidFrom = new DateOnly(2030, 1, 1), PreparedBy = "a", ApprovedBy = "b", Approved = true, Status = ProfileStatus.Approved,
                ParametersJson = System.Text.Json.JsonSerializer.Serialize(parameters, EmissionRules.Json),
            });
            await db.SaveChangesAsync();
        }
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = "sirket", password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        object Voyage(string date) => new
        {
            departurePort = "BRSSZ", arrivalPort = "NLRTM", departureDate = date, arrivalDate = date, distanceNm = 5000, seaHours = 400,
            etsYear = 0, iceClass = false, fuels = new[] { new { fuelKey = "HFO", mass = 100m } },
        };
        async Task<decimal> Ets(string date)
        {
            var r = await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages", Voyage(date));
            Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
            return System.Text.Json.JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("records").EnumerateArray()
                .Single(x => x.GetProperty("regime").GetString() == "Ets").GetProperty("total").GetDecimal();
        }
        var line = new FuelLine("HFO", 100m, "Not applicable", "non-EU→EU");
        // 2030'dan önce: o tarihte yürürlükteki profil (%50) — kayıt ile önizleme aynı sonucu verir
        var before = await Ets("2029-05-01");
        var previewBefore = System.Text.Json.JsonDocument.Parse(await (await client.PostAsJsonAsync("/api/emissions/compute", new
        {
            fuels = new[] { new { fuelKey = "HFO", mass = 100m, category = "non-EU→EU" } }, etsYear = 2029, iceClass = false, date = "2029-05-01",
        })).Content.ReadAsStringAsync()).RootElement.GetProperty("ets").GetDecimal();
        Assert.Equal(previewBefore, before);
        Assert.Equal(2 * EmissionCalculator.EtsTotalCo2([line], 2030, false), await Ets("2030-05-01"));      // yeni profil: %100 (AR5)
        Assert.True(await Ets("2030-06-01") > before);

        // önizleme de aynı profili kullanır
        var preview = await client.PostAsJsonAsync("/api/emissions/compute", new
        {
            fuels = new[] { new { fuelKey = "HFO", mass = 100m, category = "non-EU→EU" } }, etsYear = 2030, iceClass = false, date = "2030-05-01",
        });
        var body = System.Text.Json.JsonDocument.Parse(await preview.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(2 * EmissionCalculator.EtsTotalCo2([line], 2030, false), body.GetProperty("ets").GetDecimal());
        Assert.Equal("ETS-2030.1", body.GetProperty("ruleVersions").GetProperty("ets").GetString());
        Assert.Equal(EmissionCalculator.Mrv(line).Co2, body.GetProperty("lines")[0].GetProperty("mrv").GetProperty("co2").GetDecimal());

        // rapor ekranı: her satır kendi tarihinin sürümüyle ve kendi seferinin buz sınıfıyla hesaplanır; satırın sürümü yanıtta
        var mixed = System.Text.Json.JsonDocument.Parse(await (await client.PostAsJsonAsync("/api/emissions/compute", new
        {
            fuels = new object[]
            {
                new { fuelKey = "HFO", mass = 100m, category = "non-EU→EU", date = "2029-05-01" },
                new { fuelKey = "HFO", mass = 100m, category = "non-EU→EU", date = "2030-05-01" },
                new { fuelKey = "HFO", mass = 100m, category = "non-EU→EU", date = "2030-05-01", iceClass = true },
            },
            etsYear = 2030, iceClass = false,
        })).Content.ReadAsStringAsync()).RootElement.GetProperty("lines");
        Assert.NotEqual("ETS-2030.1", mixed[0].GetProperty("ruleVersions").GetProperty("ets").GetString());
        Assert.Equal("ETS-2030.1", mixed[1].GetProperty("ruleVersions").GetProperty("ets").GetString());
        Assert.Equal(previewBefore, mixed[0].GetProperty("ets").GetProperty("co2e").GetDecimal());
        Assert.Equal(EmissionCalculator.EtsTotalCo2([line], 2030, true) * 2, mixed[2].GetProperty("ets").GetProperty("co2e").GetDecimal());

        // kural sürümü olmayan tarih (AB MRV 2018'de başladı): hesap yapılmaz, sefer kaydedilmez
        var old = await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages", Voyage("2017-06-01"));
        Assert.Equal(System.Net.HttpStatusCode.UnprocessableEntity, old.StatusCode);
        var error = System.Text.Json.JsonDocument.Parse(await old.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("rule_version_missing", error.GetProperty("code").GetString());
        Assert.Equal("There is no approved rule version for MRV on 01.06.2017; no calculation was made.", error.GetProperty("message").GetString());
    }
}
