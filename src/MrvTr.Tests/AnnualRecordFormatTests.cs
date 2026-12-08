using System.Text.Json;
using MrvTr.Application.Annual;
using MrvTr.Domain.Emissions;

namespace MrvTr.Tests;

/// <summary>
/// Yıllık emisyon kaydı veritabanında JSON olarak saklanır (AnnualEmission.Payload). Bu testler, biçimi tanımlayan tipler
/// taşındığında ya da değiştiğinde MEVCUT kayıtların okunmaya devam ettiğini ve alan adlarının değişmediğini denetler.
/// Bir alanın adı değişirse bu test kırılır: ad değişikliği ancak bir veri göçüyle yapılır.
/// </summary>
public class AnnualRecordFormatTests
{
    // Sistemin kaydettiği biçimde bir yıllık kayıt (alan adları web JSON: camelCase)
    private const string StoredPayload = """
    {
      "period": 2024, "fromDate": "2024-01-01", "toDate": "2024-06-30", "partial": true, "discriminateIce": false,
      "sourceIds": ["11111111-1111-1111-1111-111111111111", "22222222-2222-2222-2222-222222222222"],
      "rows": [
        { "fuelKey": "HFO", "amount": 100, "sourceClass": "Main engine", "category": "EU–EU", "activity": "Voyage", "report": "Voyage",
          "sourceType": null, "sourceName": null, "diff": null, "ef": "3.114", "mrv": 312.5, "ets": 125.0, "dcs": 311.4, "manual": false,
          "mrvGas": { "ch4": 0.005, "co2": 311.4, "n2o": 0.018 }, "etsGas": { "ch4": 0, "co2": 125.0, "n2o": 0 }, "sourceKey": "ABC" },
        { "fuelKey": "MDO", "amount": 10, "sourceClass": "Auxiliary engine", "category": "Out of scope", "activity": "Voyage", "report": "Voyage",
          "sourceType": null, "sourceName": null, "diff": null, "ef": "3.206", "mrv": 32.1, "ets": 0, "dcs": 32.06, "manual": false }
      ],
      "manualRows": [],
      "distanceNm": 1500, "seaHours": 120,
      "measurements": { "regularDistanceNm": 1400, "iceDistanceNm": 100, "regularSeaHours": 110, "iceSeaHours": 10, "anchorageHours": 5, "transportWorkMass": null },
      "excludedSourceKeys": [], "totalsOverrides": null, "automaticFill": true
    }
    """;

    private static AnnualEmission Stored() => new() { Period = 2024, RecordedAt = new DateTime(2024, 7, 1, 0, 0, 0, DateTimeKind.Utc), Payload = StoredPayload };

    [Fact]
    public void Stored_record_is_read_with_all_values()
    {
        var details = AnnualRecords.Read(Stored());

        Assert.Equal(new DateOnly(2024, 6, 30), details.ToDate);
        Assert.True(details.Partial);
        Assert.Equal(2, details.SourceIds.Length);
        Assert.Equal(2, details.Rows.Count);
        Assert.Equal(311.4m, details.Rows[0].MrvGas!.Co2);
        Assert.Equal(1400m, details.Measurements!.RegularDistanceNm);
        Assert.Equal((new DateOnly(2024, 1, 1), new DateOnly(2024, 6, 30), true), AnnualRecords.Range(Stored()));
    }

    [Fact]
    public void Report_figures_exclude_out_of_scope_rows()
    {
        var figures = AnnualRecords.ReportFigures(Stored());

        Assert.Equal(312.5m, figures.Total);          // H59: "Out of scope" satırı MRV toplamına girmez
        Assert.Equal(1400m, figures.DistanceNm);      // buz ayrı gösterilmiyor: yalnız normal seyir
        Assert.Equal(110m, figures.SeaHours);
        Assert.Equal(110m, figures.FuelConsumption);
        Assert.Equal(2, figures.SourceVoyages);
    }

    [Fact]
    public void Field_names_of_the_stored_format_do_not_change()
    {
        var json = JsonSerializer.Serialize(AnnualRecords.Read(Stored()), AnnualRecords.Json);
        using var doc = JsonDocument.Parse(json);
        var top = doc.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();
        var row = doc.RootElement.GetProperty("rows")[0].EnumerateObject().Select(p => p.Name).ToHashSet();

        string[] expectedTop = ["period", "fromDate", "toDate", "partial", "discriminateIce", "sourceIds", "rows", "manualRows",
            "distanceNm", "seaHours", "id", "recordedAt", "measurements", "excludedSourceKeys", "totalsOverrides", "automaticFill",
            "emissionReportStatus", "company", "readOnly", "mrvGwp", "etsGwp"];   // mrvGwp: kaydın hesaplandığı MRV profilinin GWP'si (eklendi)
        string[] expectedRow = ["fuelKey", "amount", "sourceClass", "category", "activity", "report", "sourceType", "sourceName",
            "diff", "ef", "mrv", "ets", "dcs", "manual", "mrvGas", "etsGas", "sourceKey"];
        Assert.True(top.SetEquals(expectedTop), "Kayıt alanları değişti: " + string.Join(", ", top.Except(expectedTop).Concat(expectedTop.Except(top))));
        Assert.True(row.SetEquals(expectedRow), "Satır alanları değişti: " + string.Join(", ", row.Except(expectedRow).Concat(expectedRow.Except(row))));
    }
}
