using System.Net.Http.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// M3 izlenebilir hesap (rapor YG-041/042/045): sefer kaydı rejim başına DEĞİŞMEZ hesaplama
/// kaydı üretir; her kayıt kullanılan rejim profili sürümünü ve girdi anlık görüntüsü özetini taşır.
/// </summary>
public class VoyageApiTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Fact]
    public async Task Recording_voyage_creates_immutable_regime_calculation_records()
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login",
            new { username = "sirket", password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();

        // Tablo 4 seferi (9308182, sirket'in gemisi)
        var voyage = new
        {
            departurePort = "BRSSZ", arrivalPort = "NLRTM",
            departureDate = "2026-03-01", arrivalDate = "2026-03-04",
            distanceNm = 6000, seaHours = 480, etsYear = 2026, iceClass = false,
            fuels = new[]
            {
                new { fuelKey = "HFO", mass = 520, category = "non-EU→EU" },
                new { fuelKey = "MDO", mass = 12, category = "non-EU→EU" },
                new { fuelKey = "MDO", mass = 9, category = "Within port" },
            },
        };
        (await client.PostAsJsonAsync("/api/fleet/ships/9308182/voyages", voyage)).EnsureSuccessStatusCode();

        var get = await client.GetFromJsonAsync<VoyagesEnvelope>("/api/fleet/ships/9308182/voyages");
        Assert.NotNull(get);
        Assert.Equal(1, get!.Count); // izole konteyner → yalnız bu seferin kaydı

        var records = get.Voyages[0].Records;
        Assert.Equal(3, records.Count); // tek seferden üç rejim kaydı (YG-029)

        decimal Total(string regime) => Math.Round(records.Single(r => r.Regime == regime).Total, 2);
        Assert.Equal(1713.17m, Total("Mrv"));
        Assert.Equal(871.23m, Total("Ets"));
        Assert.Equal(1686.61m, Total("Dcs"));

        // İzlenebilirlik: her kayıt profil kural sürümü + girdi anlık görüntüsü özeti taşır
        Assert.All(records, r => Assert.False(string.IsNullOrWhiteSpace(r.RuleVersion)));
        Assert.All(records, r => Assert.False(string.IsNullOrWhiteSpace(r.InputHash)));
        // Aynı sefer → aynı girdi özeti (tek anlık görüntü)
        Assert.Single(records.Select(r => r.InputHash).Distinct());
    }

    [Fact]
    public async Task Bulk_upload_creates_voyages_with_traceable_records()
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login",
            new { username = "sirket", password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();

        // THETIS "Upload file of voyage emissions" — ; ile ayrılmış CSV, satır başına bir sefer
        var csv = "departurePort;arrivalPort;departureDate;arrivalDate;distanceNm;fuelKey;mass;category\n"
                + "BRSSZ;NLRTM;2026-03-01;2026-03-04;6000;HFO;520;non-EU→EU\n"
                + "NLRTM;BRSSZ;2026-04-01;2026-04-04;6000;MDO;200;EU–EU\n";
        var up = await client.PostAsJsonAsync("/api/fleet/ships/9127459/voyages/upload",
            new { csv, etsYear = 2026, iceClass = false });
        up.EnsureSuccessStatusCode();
        var res = await up.Content.ReadFromJsonAsync<UploadResult>();
        Assert.Equal(2, res!.Created);
        Assert.Equal(0, res.Failed);

        // Toplu yüklenen her sefer, tek tek girilmiş gibi 3 rejim izlenebilir kaydı üretir
        var get = await client.GetFromJsonAsync<VoyagesEnvelope>("/api/fleet/ships/9127459/voyages");
        Assert.Equal(2, get!.Count);
        Assert.All(get.Voyages, v => Assert.Equal(3, v.Records.Count));
    }

    private sealed record VoyagesEnvelope(int Count, List<VoyageDto> Voyages);
    private sealed record VoyageDto(List<RecordDto> Records);
    private sealed record RecordDto(string Regime, decimal Total, string RuleVersion, string InputHash);
    private sealed record UploadResult(int Created, int Failed, string[] Errors);
}
