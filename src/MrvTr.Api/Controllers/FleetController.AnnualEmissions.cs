using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Domain.Activity;
using MrvTr.Domain.Emissions;

namespace MrvTr.Api.Controllers;

public partial class FleetController
{
    private const string FuelConsumption = "Fuel Consumption";
    private static readonly JsonSerializerOptions AnnualJson = new(JsonSerializerDefaults.Web);
    private static readonly HashSet<string> AnnualScopedCategories = ["EU–EU", "EU→non-EU", "non-EU→EU", InPortCategory];

    public record AnnualPreviewRequest(int Period, DateOnly FromDate, DateOnly ToDate);
    public record AnnualSaveRequest(
        int Period, DateOnly FromDate, DateOnly ToDate, bool Partial, bool DiscriminateIce,
        Guid[]? SourceIds, AnnualManualRow?[]? ManualRows,
        AnnualMeasurements? Measurements = null, string[]? ExcludedSourceKeys = null,
        AnnualTotalsOverrides? TotalsOverrides = null, bool? AutomaticFill = null);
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

    private record AnnualGas(decimal Ch4, decimal Co2, decimal N2o)
    {
        public static AnnualGas From(LineEmission emissions) => new(emissions.Ch4, emissions.Co2, emissions.N2o);
    }
    private record AnnualEmissionRow(
        string FuelKey, decimal Amount, string SourceClass, string Category, string Activity, string Report,
        string? SourceType, string? SourceName, string? Diff, string Ef,
        decimal Mrv, decimal Ets, decimal Dcs, bool Manual, AnnualGas? MrvGas = null, AnnualGas? EtsGas = null)
    {
        public string? SourceKey => Manual ? null : Convert.ToHexString(SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(new[] { FuelKey, SourceClass, Category, Activity }, AnnualJson)));
    }
    private record AnnualDetails(
        int Period, DateOnly FromDate, DateOnly ToDate, bool Partial, bool DiscriminateIce,
        Guid[] SourceIds, IReadOnlyList<AnnualEmissionRow> Rows, IReadOnlyList<AnnualManualRow> ManualRows,
        decimal? DistanceNm, decimal? SeaHours, Guid? Id = null, DateTime? RecordedAt = null,
        AnnualMeasurements? Measurements = null, string[]? ExcludedSourceKeys = null,
        AnnualTotalsOverrides? TotalsOverrides = null, bool? AutomaticFill = null,
        string? EmissionReportStatus = null, string? Company = null, bool ReadOnly = false);

    [HttpGet("ships/{imo}/annual-emissions")]
    public async Task<IActionResult> ShipAnnualEmissions(string imo, CancellationToken token)
    {
        var (shipId, company, error) = await GetShipForReadAsync(imo, token);
        if (error is not null) return error;

        var companyId = company!.Id;
        var saved = await db.AnnualEmissions.AsNoTracking()
            .Where(record => record.ShipId == shipId && record.CompanyId == companyId)
            .OrderByDescending(record => record.Period)
            .ToListAsync(token);
        var savedPeriods = saved.Select(record => record.Period).ToArray();
        var reportStatuses = await GetAnnualReportStatusesAsync(shipId, companyId, savedPeriods, token);
        var items = saved.Select(record => ReadAnnualDetails(record) with
        {
            Company = company.Name,
            EmissionReportStatus = reportStatuses.GetValueOrDefault(record.Period),
        });
        var sourceYears = await db.Voyages.AsNoTracking()
            .Where(voyage => voyage.ShipId == shipId && voyage.CompanyId == companyId &&
                voyage.DepartureDate.Year >= 2016 && voyage.DepartureDate.Year == voyage.ArrivalDate.Year)
            .Select(voyage => voyage.DepartureDate.Year)
            .Distinct().ToListAsync(token);
        var availablePeriods = sourceYears.Union(savedPeriods).OrderDescending();

        // Kısmi raporlama (şirket değişimi): aynı gemide ÖNCEKİ şirketlerin yıllık kayıtları salt-okunur
        // görünür; önceki şirketin gönderilmiş MRV raporları "Documents from previous company" olur.
        var foreign = await db.AnnualEmissions.AsNoTracking()
            .Where(record => record.ShipId == shipId && record.CompanyId != companyId)
            .Join(db.Organizations, record => record.CompanyId, org => org.Id, (record, org) => new { record, org.Name })
            .OrderByDescending(x => x.record.Period).ToListAsync(token);
        var foreignItems = foreign.Select(x => ReadAnnualDetails(x.record) with { Company = x.Name, ReadOnly = true });
        var previousReports = await db.EmissionReports.AsNoTracking()
            .Where(report => report.ShipId == shipId && report.CompanyId != companyId && report.Regime == Regime.Mrv &&
                report.Status != MrvTr.Domain.Reporting.EmissionReportStatus.Taslak)
            .OrderByDescending(report => report.Period)
            .Select(report => new { report.Id, report.Period, report.Revision, status = report.Status.ToString(),
                company = report.Company.Name, report.Total, report.UpdatedAt })
            .ToListAsync(token);
        return Ok(new { items = items.Concat(foreignItems), availablePeriods, previousReports });
    }

    [HttpPost("ships/{imo}/annual-emissions/preview")]
    public async Task<IActionResult> PreviewAnnualEmissions(string imo, AnnualPreviewRequest req, CancellationToken token)
    {
        var (shipId, company, error) = await GetAnnualShipAsync(imo, token);
        if (error is not null) return error;
        if (!ValidAnnualRange(req.Period, req.FromDate, req.ToDate))
            return UnprocessableEntity(new { message = "Reporting dates must be within the selected year and in chronological order." });

        var partial = req.FromDate != new DateOnly(req.Period, 1, 1) || req.ToDate != new DateOnly(req.Period, 12, 31);
        var sources = await GetAnnualSourcesAsync(shipId, company!.Id, req.FromDate, req.ToDate, null, token);
        var details = await BuildAnnualDetailsAsync(req.Period, req.FromDate, req.ToDate, partial, false, sources, [], token);
        return Ok(details with { AutomaticFill = true, Company = company.Name });
    }

    [HttpPost("ships/{imo}/annual-emissions")]
    public async Task<IActionResult> SaveAnnualEmissions(string imo, AnnualSaveRequest req, CancellationToken token)
    {
        var (shipId, company, error) = await GetAnnualShipAsync(imo, token);
        if (error is not null) return error;
        if (!ValidAnnualRange(req.Period, req.FromDate, req.ToDate))
            return UnprocessableEntity(new { message = "Reporting dates must be within the selected year and in chronological order." });

        if (!ValidAnnualMeasurements(req.Measurements) || !ValidAnnualOverrides(req.TotalsOverrides))
            return UnprocessableEntity(new { message = "Enter valid, non-negative values for annual measurements and totals." });

        var manualRows = new List<AnnualManualRow>();
        foreach (var row in req.ManualRows ?? [])
        {
            var fuelKey = OptionalText(row?.FuelKey);
            var category = OptionalText(row?.Category) ?? "EU–EU";
            var report = OptionalText(row?.Report) ?? FuelConsumption;
            var activity = OptionalText(row?.Activity) ?? category;
            if (row is null || fuelKey is null || !EmissionCalculator.Factors.ContainsKey(fuelKey) ||
                row.Mass is <= 0 or >= 10_000_000_000m || !EmissionCalculator.CategoryFactor.ContainsKey(category) ||
                !string.Equals(report, FuelConsumption, StringComparison.OrdinalIgnoreCase) ||
                !ValidAnnualActivity(category, activity))
                return UnprocessableEntity(new { message = "A fuel line requires a valid fuel type, amount, scope and fuel consumption report type." });

            manualRows.Add(row with
            {
                FuelKey = fuelKey, Category = category, Report = FuelConsumption, Activity = activity,
                Machine = OptionalText(row.Machine) ?? "Not applicable",
                SourceType = OptionalText(row.SourceType), SourceName = OptionalText(row.SourceName), Diff = OptionalText(row.Diff),
            });
        }

        var companyId = company!.Id;
        var sourceIds = req.SourceIds?.Distinct().ToArray() ?? [];
        var sources = await GetAnnualSourcesAsync(shipId, companyId, req.FromDate, req.ToDate, sourceIds, token);
        if (sources.Count != sourceIds.Length)
            return Conflict(new { message = "The selected activity records have changed. Run the automatic fill again." });

        var details = await BuildAnnualDetailsAsync(
            req.Period, req.FromDate, req.ToDate, req.Partial, req.DiscriminateIce, sources, manualRows, token);
        var excluded = (req.ExcludedSourceKeys ?? []).ToHashSet(StringComparer.Ordinal);
        var availableSourceKeys = details.Rows.Where(row => !row.Manual).Select(row => row.SourceKey!).ToHashSet(StringComparer.Ordinal);
        if (!excluded.IsSubsetOf(availableSourceKeys))
            return Conflict(new { message = "The selected emission lines have changed. Run the automatic fill again." });

        details = details with
        {
            Rows = details.Rows.Where(row => row.Manual || !excluded.Contains(row.SourceKey!)).ToArray(),
            Measurements = req.Measurements,
            ExcludedSourceKeys = [.. excluded.Order(StringComparer.Ordinal)],
            TotalsOverrides = req.TotalsOverrides,
            AutomaticFill = req.AutomaticFill ?? sourceIds.Length > 0,
        };
        var reportStatuses = await GetAnnualReportStatusesAsync(shipId, companyId, [req.Period], token);
        var payload = JsonSerializer.Serialize(details, AnnualJson);
        var recordedAt = DateTime.UtcNow;

        // A concurrent save of the same period updates a single record and retains its original identifier.
        var ids = await db.Database.SqlQuery<Guid>($"""
            INSERT INTO "AnnualEmissions" ("Id", "ShipId", "CompanyId", "Period", "RecordedAt", "Payload")
            VALUES ({Guid.NewGuid()}, {shipId}, {companyId}, {req.Period}, {recordedAt}, {payload})
            ON CONFLICT ("ShipId", "CompanyId", "Period") DO UPDATE
            SET "RecordedAt" = EXCLUDED."RecordedAt", "Payload" = EXCLUDED."Payload"
            RETURNING "Id" AS "Value"
            """).ToListAsync(token);

        return Ok(details with
        {
            Id = ids.Single(),
            RecordedAt = recordedAt,
            Company = company.Name,
            EmissionReportStatus = reportStatuses.GetValueOrDefault(req.Period),
        });
    }

    [HttpDelete("ships/{imo}/annual-emissions/{id:guid}")]
    public async Task<IActionResult> DeleteAnnualEmissions(string imo, Guid id, CancellationToken token)
    {
        var (shipId, company, error) = await GetAnnualShipAsync(imo, token);
        if (error is not null) return error;

        var companyId = company!.Id;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        await EmissionReportsController.LockShipForReportChangesAsync(db, shipId, token);
        var records = db.AnnualEmissions.Where(record =>
            record.Id == id && record.ShipId == shipId && record.CompanyId == companyId);
        var period = await records.Select(record => (int?)record.Period).SingleOrDefaultAsync(token);
        if (period is null) return NotFound();

        if (await db.EmissionReports.AnyAsync(report => report.ShipId == shipId && report.CompanyId == companyId &&
                report.Regime == Regime.Mrv && report.Period == period.Value, token))
            return Conflict(new { message = "An MRV emission report is linked to this annual record." });

        await records.ExecuteDeleteAsync(token);
        await transaction.CommitAsync(token);
        return NoContent();
    }

    /// <summary>
    /// Okuma: şirket kendi gemisi; doğrulayıcı (THETIS: atandığı gemide salt okunur) geminin şu anki sorumlu şirketinin verisi.
    /// </summary>
    private async Task<(Guid shipId, Organization? company, IActionResult? error)> GetShipForReadAsync(string imo, CancellationToken token)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return (Guid.Empty, null, Unauthorized());
        var org = await db.Organizations.FindAsync([user.OrganizationId], token);
        if (org?.Type == OrganizationType.YetkiliIdare)
        {
            // yetkili idare: yalnız kendisine sunulmuş (İdareye sunuldu / karar verildi) raporun gemisi ve şirketi (rapor Tablo 42)
            var sub = await db.EmissionReports.Where(r => r.Ship.Imo == imo
                    && (r.Status == MrvTr.Domain.Reporting.EmissionReportStatus.IdareyeSunuldu || r.Status == MrvTr.Domain.Reporting.EmissionReportStatus.IdariKararVerildi))
                .OrderByDescending(r => r.Period).Select(r => new { r.ShipId, r.Company }).FirstOrDefaultAsync(token);
            return sub is null ? (Guid.Empty, null, NotFound(new { message = "Ship not found." })) : (sub.ShipId, sub.Company, null);
        }
        if (org?.Type != OrganizationType.Dogrulayici) return await GetAnnualShipAsync(imo, token);
        var assigned = await db.VerifierAssignments
            .Where(a => a.Ship.Imo == imo && (a.VerifierId == org.Id || a.Verifier.ParentOrganizationId == org.Id)
                && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today))
            .Select(a => new { a.ShipId, a.Regime }).ToListAsync(token);
        if (assigned.Count == 0) return (Guid.Empty, null, NotFound(new { message = "Ship not found." }));
        var shipId = assigned[0].ShipId;
        var scopes = assigned.Select(a => LegalScopes.Of(a.Regime)).ToList();
        var holder = await db.ResponsibilityPeriods
            .Where(rp => rp.ShipId == shipId && scopes.Contains(rp.Scope) && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today))
            .OrderBy(rp => rp.Scope).Select(rp => rp.Company).FirstOrDefaultAsync(token);
        return holder is null ? (Guid.Empty, null, NotFound(new { message = "Ship not found." })) : (shipId, holder, null);
    }

    private async Task<(Guid shipId, Organization? company, IActionResult? error)> GetAnnualShipAsync(string imo, CancellationToken token)
    {
        var (company, error) = await GetCompanyAsync();
        if (error is not null) return (Guid.Empty, null, error);

        var companyId = company!.Id;
        var shipId = await db.ResponsibilityPeriods
            .Where(period => period.Ship.Imo == imo && period.CompanyId == companyId &&
                period.StartDate <= Today && (period.EndDate == null || period.EndDate > Today))
            .Select(period => (Guid?)period.ShipId)
            .FirstOrDefaultAsync(token);
        return shipId is { } id
            ? (id, company, null)
            : (Guid.Empty, null, NotFound(new { message = "You have no active responsibility for this ship." }));
    }

    private async Task<Dictionary<int, string>> GetAnnualReportStatusesAsync(
        Guid shipId, Guid companyId, int[] periods, CancellationToken token)
    {
        if (periods.Length == 0) return [];

        var reports = await db.EmissionReports.AsNoTracking()
            .Where(report => report.ShipId == shipId && report.CompanyId == companyId &&
                report.Regime == Regime.Mrv && periods.Contains(report.Period))
            .Select(report => new { report.Period, report.Status })
            .ToListAsync(token);
        return reports.GroupBy(report => report.Period)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single().Status.ToString());
    }

    private static bool ValidAnnualRange(int period, DateOnly from, DateOnly to) =>
        period >= 2016 && from.Year == period && to.Year == period && from <= to;

    private static bool ValidAnnualActivity(string category, string activity) =>
        activity == category || (category == InPortCategory
            ? activity is "Port call" or "At berth" or "Movement" or "At anchorage"
            : activity == "Voyage");

    private static bool ValidAnnualValue(decimal? value) => value is null or (>= 0m and < 1_000_000_000_000_000m);

    private static bool ValidAnnualMeasurements(AnnualMeasurements? measures) =>
        measures is null || new[] { measures.RegularDistanceNm, measures.IceDistanceNm, measures.RegularSeaHours,
            measures.IceSeaHours, measures.AnchorageHours, measures.TransportWorkMass }.All(ValidAnnualValue);

    private static bool ValidAnnualOverrides(AnnualTotalsOverrides? overrides) => overrides is null ||
        (ValidGasOverrides(overrides.Mrv, mrv: true) && ValidGasOverrides(overrides.Ets, mrv: false) &&
         (overrides.Ccs is null || overrides.Ccs.All(pair => AnnualScopedCategories.Contains(pair.Key) &&
             pair.Value is { } value && ValidAnnualValue(value.Storage) && ValidAnnualValue(value.Utilisation))));

    private static bool ValidGasOverrides(Dictionary<string, AnnualGasOverride?>? rows, bool mrv) =>
        rows is null || rows.All(pair => (AnnualScopedCategories.Contains(pair.Key) || mrv && pair.Key is "At berth" or "Out of scope") &&
            pair.Value is { } value && ValidAnnualValue(value.Ch4) && ValidAnnualValue(value.Co2) && ValidAnnualValue(value.N2o));

    private static AnnualDetails ReadAnnualDetails(AnnualEmission saved)
    {
        var details = JsonSerializer.Deserialize<AnnualDetails>(saved.Payload, AnnualJson)!;
        return details with
        {
            Id = saved.Id,
            RecordedAt = saved.RecordedAt,
            AutomaticFill = details.AutomaticFill ?? details.SourceIds.Length > 0,
            Rows = details.Rows.Select(row => RestoreAnnualGas(row, saved.Period)).ToArray(),
        };
    }

    internal const string OutOfScope = "Out of scope";

    /// <summary>Yıllık kaydın dayandığı sefer/liman kayıtları (otomatik doldurmanın seçtiği kaynaklar).</summary>
    internal static Guid[] ReadAnnualSourceIds(AnnualEmission saved) => ReadAnnualDetails(saved).SourceIds;

    internal record AnnualReportFigures(
        decimal? Total, decimal? DistanceNm, decimal? SeaHours, decimal FuelConsumption, int SourceVoyages);

    /// <summary>Yıllık kaydın tarih aralığı (kısmi raporlama: My Fleet "2024 (from 01/01 to 15/05)").</summary>
    internal static (DateOnly From, DateOnly To, bool Partial) ReadAnnualRange(AnnualEmission saved)
    {
        var details = ReadAnnualDetails(saved);
        return (details.FromDate, details.ToDate, details.Partial);
    }

    internal static AnnualReportFigures ReadAnnualReportFigures(AnnualEmission saved)
    {
        var details = ReadAnnualDetails(saved);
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
                total += co2 + ch4 * EmissionCalculator.GwpCh4 + n2o * EmissionCalculator.GwpN2o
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

    private static AnnualEmissionRow RestoreAnnualGas(AnnualEmissionRow row, int period)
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

    private async Task<List<Voyage>> GetAnnualSourcesAsync(
        Guid shipId, Guid companyId, DateOnly from, DateOnly to, Guid[]? selectedIds, CancellationToken token)
    {
        if (selectedIds is { Length: 0 }) return [];

        var fuelKeys = EmissionCalculator.Factors.Keys.ToArray();
        var sources = db.Voyages.AsNoTracking().Include(voyage => voyage.FuelEntries)
            .Where(voyage => voyage.ShipId == shipId && voyage.CompanyId == companyId &&
                voyage.DepartureDate >= from && voyage.DepartureDate <= to &&
                voyage.ArrivalDate >= from && voyage.ArrivalDate <= to &&
                voyage.FuelEntries.Any(fuel => fuel.Mass > 0 && fuelKeys.Contains(fuel.FuelKey)));
        if (selectedIds is not null) sources = sources.Where(voyage => selectedIds.Contains(voyage.Id));

        return await sources.OrderBy(voyage => voyage.DepartureDate).ThenBy(voyage => voyage.Id).ToListAsync(token);
    }

    private async Task<AnnualDetails> BuildAnnualDetailsAsync(
        int period, DateOnly from, DateOnly to, bool partial, bool discriminateIce, IReadOnlyList<Voyage> sources,
        IReadOnlyList<AnnualManualRow> manualRows, CancellationToken token)
    {
        var sourceIds = sources.Select(voyage => voyage.Id).ToArray();
        var iceSources = await FindAnnualIceSourcesAsync(sourceIds, token);
        var automaticRows = sources
            .SelectMany(voyage => voyage.FuelEntries.Where(fuel => fuel.Mass > 0 && EmissionCalculator.Factors.ContainsKey(fuel.FuelKey)),
                (voyage, fuel) => CalculateAnnualRow(
                    new FuelLine(fuel.FuelKey, fuel.Mass, fuel.Machine, fuel.Category, fuel.RedII),
                    period, iceSources.Contains(voyage.Id),
                    fuel.PortActivity ?? voyage.PortActivity ?? (fuel.Category == InPortCategory ? "Port call" : "Voyage")))
            .GroupBy(row => new { row.FuelKey, row.SourceClass, row.Category, row.Activity })
            .Select(group => group.First() with
            {
                Amount = group.Sum(row => row.Amount), Mrv = group.Sum(row => row.Mrv),
                Ets = group.Sum(row => row.Ets), Dcs = group.Sum(row => row.Dcs),
                MrvGas = SumAnnualGas(group.Select(row => row.MrvGas!)),
                EtsGas = SumAnnualGas(group.Select(row => row.EtsGas!)),
            })
            .OrderBy(row => row.Activity).ThenBy(row => row.FuelKey).ThenBy(row => row.SourceClass).ThenBy(row => row.Category);
        var manualDetails = manualRows.Select(row => CalculateAnnualRow(
            new FuelLine(row.FuelKey!, row.Mass, row.Machine!, row.Category!), period, false,
            row.Activity ?? row.Category!, row));

        return new AnnualDetails(period, from, to, partial, discriminateIce, sourceIds,
            automaticRows.Concat(manualDetails).ToArray(), manualRows,
            sources.Any(voyage => voyage.DistanceNm.HasValue) ? sources.Sum(voyage => voyage.DistanceNm) : null,
            sources.Any(voyage => voyage.SeaHours.HasValue) ? sources.Sum(voyage => voyage.SeaHours) : null);
    }

    private async Task<HashSet<Guid>> FindAnnualIceSourcesAsync(Guid[] sourceIds, CancellationToken token)
    {
        if (sourceIds.Length == 0) return [];

        var snapshots = await db.CalculationRecords.AsNoTracking()
            .Where(record => sourceIds.Contains(record.VoyageId) && record.Regime == Regime.Ets)
            .OrderByDescending(record => record.ComputedAt)
            .Select(record => new { record.VoyageId, record.InputSnapshot.Payload })
            .ToListAsync(token);
        return snapshots.DistinctBy(snapshot => snapshot.VoyageId)
            .Where(snapshot => JsonSerializer.Deserialize<AnnualSourceInput>(snapshot.Payload, AnnualJson)?.IceClass == true)
            .Select(snapshot => snapshot.VoyageId).ToHashSet();
    }

    private record AnnualSourceInput(bool IceClass);

    private static AnnualGas SumAnnualGas(IEnumerable<AnnualGas> gases)
    {
        decimal ch4 = 0, co2 = 0, n2o = 0;
        foreach (var gas in gases)
        {
            ch4 += gas.Ch4;
            co2 += gas.Co2;
            n2o += gas.N2o;
        }
        return new AnnualGas(ch4, co2, n2o);
    }

    private static AnnualEmissionRow CalculateAnnualRow(
        FuelLine line, int period, bool ice, string activity, AnnualManualRow? manual = null)
    {
        var emissions = EmissionCalculator.Mrv(line);
        var ets = EmissionCalculator.EtsBreakdown(emissions, line, period, ice);
        return new AnnualEmissionRow(line.FuelKey, line.Mass, line.Machine, line.Category, activity,
            FuelConsumption, manual?.SourceType, manual?.SourceName, manual?.Diff, "Default",
            emissions.Co2e, ets.Co2e, emissions.Co2, manual is not null, AnnualGas.From(emissions), AnnualGas.From(ets));
    }
}
