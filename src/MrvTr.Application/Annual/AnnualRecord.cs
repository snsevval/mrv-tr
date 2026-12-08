using System.Security.Cryptography;
using System.Text.Json;
using MrvTr.Domain.Emissions;

namespace MrvTr.Application.Annual;

// Yıllık emisyon kaydının (AnnualEmission.Payload) JSON BİÇİMİ.
//
// DİKKAT: bu tipler veritabanında saklanan resmî verinin biçimidir. Bir alanın adını değiştirmek ya da silmek
// mevcut kayıtların okunamamasına yol açar (AnnualRecordFormatTests bunu denetler). Yeni alan eklenebilir
// (eski kayıtta yoksa null / varsayılan gelir); ad değişikliği ancak bir veri göçüyle yapılır.

public record AnnualManualRow(
    string? FuelKey, decimal Mass, string? Machine, string? Category, string? Report,
    string? SourceType, string? SourceName, string? Diff, string? Activity = null);

public record AnnualMeasurements(
    decimal? RegularDistanceNm, decimal? IceDistanceNm, decimal? RegularSeaHours,
    decimal? IceSeaHours, decimal? AnchorageHours, decimal? TransportWorkMass);

public record AnnualGasOverride(decimal? Ch4, decimal? Co2, decimal? N2o);

public record AnnualCcsOverride(decimal? Storage, decimal? Utilisation);

public record AnnualTotalsOverrides(
    Dictionary<string, AnnualGasOverride?>? Mrv,
    Dictionary<string, AnnualGasOverride?>? Ets,
    Dictionary<string, AnnualCcsOverride?>? Ccs);

public record AnnualGas(decimal Ch4, decimal Co2, decimal N2o)
{
    public static AnnualGas From(LineEmission emissions) => new(emissions.Ch4, emissions.Co2, emissions.N2o);
}

public record AnnualEmissionRow(
    string FuelKey, decimal Amount, string SourceClass, string Category, string Activity, string Report,
    string? SourceType, string? SourceName, string? Diff, string Ef,
    decimal Mrv, decimal Ets, decimal Dcs, bool Manual, AnnualGas? MrvGas = null, AnnualGas? EtsGas = null)
{
    public string? SourceKey => Manual ? null : Convert.ToHexString(SHA256.HashData(
        JsonSerializer.SerializeToUtf8Bytes(new[] { FuelKey, SourceClass, Category, Activity }, AnnualRecords.Json)));
}

public record AnnualDetails(
    int Period, DateOnly FromDate, DateOnly ToDate, bool Partial, bool DiscriminateIce,
    Guid[] SourceIds, IReadOnlyList<AnnualEmissionRow> Rows, IReadOnlyList<AnnualManualRow> ManualRows,
    decimal? DistanceNm, decimal? SeaHours, Guid? Id = null, DateTime? RecordedAt = null,
    AnnualMeasurements? Measurements = null, string[]? ExcludedSourceKeys = null,
    AnnualTotalsOverrides? TotalsOverrides = null, bool? AutomaticFill = null,
    string? EmissionReportStatus = null, string? Company = null, bool ReadOnly = false,
    EmissionCalculator.Gwp? MrvGwp = null, EmissionCalculator.Gwp? EtsGwp = null);

/// <summary>Raporun yıllık kayıttan aldığı göstergeler.</summary>
public record AnnualReportFigures(decimal? Total, decimal? DistanceNm, decimal? SeaHours, decimal FuelConsumption, int SourceVoyages);

/// <summary>Yıllık emisyon kaydını okuma — Filo (yıllık emisyonlar) ve emisyon raporu aynı kodu kullanır.</summary>
public static class AnnualRecords
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public const string OutOfScope = "Out of scope";

    public static AnnualDetails Read(AnnualEmission saved)
    {
        var details = JsonSerializer.Deserialize<AnnualDetails>(saved.Payload, Json)!;
        return details with
        {
            Id = saved.Id,
            RecordedAt = saved.RecordedAt,
            AutomaticFill = details.AutomaticFill ?? details.SourceIds.Length > 0,
            Rows = details.Rows.Select(row => RestoreGas(row, saved.Period)).ToArray(),
        };
    }

    /// <summary>Yıllık kaydın dayandığı sefer/liman kayıtları (otomatik doldurmanın seçtiği kaynaklar).</summary>
    public static Guid[] SourceIds(AnnualEmission saved) => Read(saved).SourceIds;

    /// <summary>Yıllık kaydın tarih aralığı (kısmi raporlama: My Fleet "2024 (from 01/01 to 15/05)").</summary>
    public static (DateOnly From, DateOnly To, bool Partial) Range(AnnualEmission saved)
    {
        var details = Read(saved);
        return (details.FromDate, details.ToDate, details.Partial);
    }

    public static AnnualReportFigures ReportFigures(AnnualEmission saved)
    {
        var details = Read(saved);
        var overrides = details.TotalsOverrides?.Mrv;
        // H59: "Out of scope" satırları MRV kapsamında değildir; resmî MRV toplamına girmez (yalnız bilgi için listelenir)
        decimal? total = details.Rows.Where(row => row.Category != OutOfScope).Sum(row => row.Mrv);
        if (overrides is not null)
        {
            // At berth is already included in Within port and is not added to the aggregate.
            foreach (var (category, value) in overrides)
            {
                if (category == "At berth" || category == OutOfScope || value is null ||
                    (value.Ch4 is null && value.Co2 is null && value.N2o is null)) continue;

                var rows = details.Rows.Where(row => row.Category == category).ToArray();
                var hasBreakdown = rows.All(row => row.MrvGas is not null);
                var ch4 = value.Ch4 ?? (hasBreakdown ? rows.Sum(row => row.MrvGas!.Ch4) : null);
                var co2 = value.Co2 ?? (hasBreakdown ? rows.Sum(row => row.MrvGas!.Co2) : null);
                var n2o = value.N2o ?? (hasBreakdown ? rows.Sum(row => row.MrvGas!.N2o) : null);
                // kaydın kendi MRV profilinin GWP'si (eski kayıtlarda AR5)
                var gwp = details.MrvGwp ?? EmissionCalculator.Gwp.Ar5;
                total += co2 + ch4 * gwp.Ch4 + n2o * gwp.N2o
                    - rows.Sum(row => row.Mrv);
            }
        }

        var measurements = details.Measurements;
        return new AnnualReportFigures(total,
            MeasurementTotal(measurements?.RegularDistanceNm, measurements?.IceDistanceNm, details.DistanceNm),
            MeasurementTotal(measurements?.RegularSeaHours, measurements?.IceSeaHours, details.SeaHours),
            details.Rows.Sum(row => row.Amount), details.SourceIds.Length);

        decimal? MeasurementTotal(decimal? regular, decimal? ice, decimal? fallback) => regular is null
            ? fallback ?? (details.DiscriminateIce ? ice : null)
            : regular + (details.DiscriminateIce ? ice ?? 0m : 0m);
    }

    /// <summary>Eski kayıtlarda gaz kırılımı yoksa hesaptan tamamlanır (yalnız hesapla birebir tutuyorsa).</summary>
    private static AnnualEmissionRow RestoreGas(AnnualEmissionRow row, int period)
    {
        if (row.MrvGas is not null && row.EtsGas is not null) return row;
        if (!EmissionCalculator.Factors.ContainsKey(row.FuelKey)) return row;

        var line = new FuelLine(row.FuelKey, row.Amount, row.SourceClass, row.Category);
        var mrv = EmissionCalculator.Mrv(line);
        var ets = EmissionCalculator.EtsBreakdown(mrv, line, period, ice: false);
        return row with
        {
            MrvGas = row.MrvGas ?? (row.Mrv == mrv.Co2e && row.Dcs == mrv.Co2 ? AnnualGas.From(mrv) : null),
            EtsGas = row.EtsGas ?? (period < 2026 || row.Ets == 0 ? new AnnualGas(0, row.Ets, 0)
                : row.Manual && row.Ets == ets.Co2e ? AnnualGas.From(ets) : null),
        };
    }
}
