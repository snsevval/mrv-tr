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
}
