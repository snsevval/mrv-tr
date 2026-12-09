using MrvTr.Application.Common;
using MrvTr.Application.Reports;
using MrvTr.Application.Annual;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Domain.Activity;
using MrvTr.Domain.Emissions;

namespace MrvTr.Application.Fleet;

public sealed partial class FleetService
{
    private const string FuelConsumption = "Fuel Consumption";
    // Yıllık kaydın JSON biçimi ve okunması servis katmanında: MrvTr.Application.Annual (AnnualRecord.cs)
    private static readonly JsonSerializerOptions AnnualJson = AnnualRecords.Json;
    private static readonly HashSet<string> AnnualScopedCategories = ["EU–EU", "EU→non-EU", "non-EU→EU", InPortCategory];

    public record AnnualPreviewRequest(int Period, DateOnly FromDate, DateOnly ToDate);
    public record AnnualSaveRequest(
        int Period, DateOnly FromDate, DateOnly ToDate, bool Partial, bool DiscriminateIce,
        Guid[]? SourceIds, AnnualManualRow?[]? ManualRows,
        AnnualMeasurements? Measurements = null, string[]? ExcludedSourceKeys = null,
        AnnualTotalsOverrides? TotalsOverrides = null, bool? AutomaticFill = null);
    public async Task<Result<object>> ShipAnnualEmissions(Actor actor, string imo, CancellationToken token)
    {
        var (shipId, company, error) = await GetShipForReadAsync(actor, imo, token);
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
    public async Task<Result<object>> PreviewAnnualEmissions(Actor actor, string imo, AnnualPreviewRequest req, CancellationToken token)
    {
        var (shipId, company, error) = await GetAnnualShipAsync(actor, imo, token);
        if (error is not null) return error;
        if (!ValidAnnualRange(req.Period, req.FromDate, req.ToDate))
            return Error.Invalid("Reporting dates must be within the selected year and in chronological order.");

        var partial = req.FromDate != new DateOnly(req.Period, 1, 1) || req.ToDate != new DateOnly(req.Period, 12, 31);
        var sources = await GetAnnualSourcesAsync(shipId, company!.Id, req.FromDate, req.ToDate, null, token);
        var built = await BuildAnnualDetailsAsync(req.Period, req.FromDate, req.ToDate, partial, false, sources, [], token);
        if (!built.IsSuccess) return built.Error!;
        return Ok(built.Value with { AutomaticFill = true, Company = company.Name });
    }
    public async Task<Result<object>> SaveAnnualEmissions(Actor actor, string imo, AnnualSaveRequest req, CancellationToken token)
    {
        var (shipId, company, error) = await GetAnnualShipAsync(actor, imo, token);
        if (error is not null) return error;
        if (!ValidAnnualRange(req.Period, req.FromDate, req.ToDate))
            return Error.Invalid("Reporting dates must be within the selected year and in chronological order.");

        if (!ValidAnnualMeasurements(req.Measurements) || !ValidAnnualOverrides(req.TotalsOverrides))
            return Error.Invalid("Enter valid, non-negative values for annual measurements and totals.");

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
                return Error.Invalid("A fuel line requires a valid fuel type, amount, scope and fuel consumption report type.");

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
            return Error.Conflict("The selected activity records have changed. Run the automatic fill again.", ErrorCodes.StaleVersion);

        var built = await BuildAnnualDetailsAsync(
            req.Period, req.FromDate, req.ToDate, req.Partial, req.DiscriminateIce, sources, manualRows, token);
        if (!built.IsSuccess) return built.Error!;
        var details = built.Value;
        var excluded = (req.ExcludedSourceKeys ?? []).ToHashSet(StringComparer.Ordinal);
        var availableSourceKeys = details.Rows.Where(row => !row.Manual).Select(row => row.SourceKey!).ToHashSet(StringComparer.Ordinal);
        if (!excluded.IsSubsetOf(availableSourceKeys))
            return Error.Conflict("The selected emission lines have changed. Run the automatic fill again.", ErrorCodes.StaleVersion);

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
    public async Task<Result<object>> DeleteAnnualEmissions(Actor actor, string imo, Guid id, CancellationToken token)
    {
        var (shipId, company, error) = await GetAnnualShipAsync(actor, imo, token);
        if (error is not null) return error;

        var companyId = company!.Id;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        await ReportAccess.LockShipForReportChangesAsync(db, shipId, token);
        var records = db.AnnualEmissions.Where(record =>
            record.Id == id && record.ShipId == shipId && record.CompanyId == companyId);
        var period = await records.Select(record => (int?)record.Period).SingleOrDefaultAsync(token);
        if (period is null) return Error.NotFound();

        if (await db.EmissionReports.AnyAsync(report => report.ShipId == shipId && report.CompanyId == companyId &&
                report.Regime == Regime.Mrv && report.Period == period.Value, token))
            return Error.Conflict("An MRV emission report is linked to this annual record.", ErrorCodes.RecordLocked);

        await records.ExecuteDeleteAsync(token);
        await transaction.CommitAsync(token);
        return Ok(Nothing.Value);
    }

    /// <summary>
    /// Gemi okunabilir mi (şirket kendi gemisi, atandığı gemide doğrulayıcı, raporu kendisine sunulmuş idare); okunamıyorsa hata.
    /// Gemiye bağlı başka okuma uçları (ör. sefere bağlı bulgular) aynı kapıdan geçer.
    /// </summary>
    public async Task<Error?> ShipReadError(Actor actor, string imo, CancellationToken token = default) =>
        (await GetShipForReadAsync(actor, imo, token)).error;

    /// <summary>
    /// Okuma: şirket kendi gemisi; doğrulayıcı (THETIS: atandığı gemide salt okunur) geminin şu anki sorumlu şirketinin verisi.
    /// </summary>
    private async Task<(Guid shipId, Organization? company, Error? error)> GetShipForReadAsync(Actor actor, string imo, CancellationToken token)
    {
        var org = actor.Organization;
        if (org?.Type == OrganizationType.YetkiliIdare)
        {
            // yetkili idare: yalnız kendisine sunulmuş (İdareye sunuldu / karar verildi) raporun gemisi ve şirketi (rapor Tablo 42)
            var sub = await db.EmissionReports.Where(r => r.Ship.Imo == imo
                    && (r.Status == MrvTr.Domain.Reporting.EmissionReportStatus.IdareyeSunuldu || r.Status == MrvTr.Domain.Reporting.EmissionReportStatus.IdariKararVerildi))
                .OrderByDescending(r => r.Period).Select(r => new { r.ShipId, r.Company }).FirstOrDefaultAsync(token);
            return sub is null ? (Guid.Empty, null, Error.NotFound("Ship not found.")) : (sub.ShipId, sub.Company, null);
        }
        if (org?.Type != OrganizationType.Dogrulayici) return await GetAnnualShipAsync(actor, imo, token);
        var assigned = await db.VerifierAssignments
            .Where(a => a.Ship.Imo == imo && (a.VerifierId == org.Id || a.Verifier.ParentOrganizationId == org.Id)
                && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today))
            .Select(a => new { a.ShipId, a.Regime }).ToListAsync(token);
        if (assigned.Count == 0) return (Guid.Empty, null, Error.NotFound("Ship not found."));
        var shipId = assigned[0].ShipId;
        var scopes = assigned.Select(a => LegalScopes.Of(a.Regime)).ToList();
        var holder = await db.ResponsibilityPeriods
            .Where(rp => rp.ShipId == shipId && scopes.Contains(rp.Scope) && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today))
            .OrderBy(rp => rp.Scope).Select(rp => rp.Company).FirstOrDefaultAsync(token);
        return holder is null ? (Guid.Empty, null, Error.NotFound("Ship not found.")) : (shipId, holder, null);
    }

    private async Task<(Guid shipId, Organization? company, Error? error)> GetAnnualShipAsync(Actor actor, string imo, CancellationToken token)
    {
        var (company, error) = Company(actor);
        if (error is not null) return (Guid.Empty, null, error);

        var companyId = company!.Id;
        var shipId = await db.ResponsibilityPeriods
            .Where(period => period.Ship.Imo == imo && period.CompanyId == companyId &&
                period.StartDate <= Today && (period.EndDate == null || period.EndDate > Today))
            .Select(period => (Guid?)period.ShipId)
            .FirstOrDefaultAsync(token);
        return shipId is { } id
            ? (id, company, null)
            : (Guid.Empty, null, Error.NotFound("You have no active responsibility for this ship."));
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

    private static AnnualDetails ReadAnnualDetails(AnnualEmission saved) => AnnualRecords.Read(saved);

    internal const string OutOfScope = AnnualRecords.OutOfScope;

    private async Task<List<Voyage>> GetAnnualSourcesAsync(
        Guid shipId, Guid companyId, DateOnly from, DateOnly to, Guid[]? selectedIds, CancellationToken token)
    {
        if (selectedIds is { Length: 0 }) return [];

        var fuelKeys = EmissionCalculator.Factors.Keys.ToArray();
        var sources = db.Voyages.AsNoTracking().Include(voyage => voyage.FuelEntries)
            .Where(voyage => voyage.ShipId == shipId && voyage.CompanyId == companyId &&
                voyage.DepartureDate >= from && voyage.DepartureDate <= to &&
                voyage.ArrivalDate >= from && voyage.ArrivalDate <= to &&
                voyage.FuelEntries.Any(fuel => fuel.Mass > 0 && fuelKeys.Contains(fuel.FuelKey)) &&
                // miktarı henüz bilinmeyen sefer yıllık kayda alınmaz (rapor gönderimi de engellenir)
                !voyage.FuelEntries.Any(fuel => fuel.Mass == null));
        if (selectedIds is not null) sources = sources.Where(voyage => selectedIds.Contains(voyage.Id));

        return await sources.OrderBy(voyage => voyage.DepartureDate).ThenBy(voyage => voyage.Id).ToListAsync(token);
    }

    private async Task<Result<AnnualDetails>> BuildAnnualDetailsAsync(
        int period, DateOnly from, DateOnly to, bool partial, bool discriminateIce, IReadOnlyList<Voyage> sources,
        IReadOnlyList<AnnualManualRow> manualRows, CancellationToken token)
    {
        var sourceIds = sources.Select(voyage => voyage.Id).ToArray();
        var iceSources = await FindAnnualIceSourcesAsync(sourceIds, token);
        // Dönemin (kaydın bitiş tarihi) yürürlükteki rejim profilleri — sefer hesabıyla aynı kural; profil yoksa hesap yapılmaz
        var approved = await db.RegimeProfiles.Where(p => p.Approved).ToListAsync(token);
        if (RegimeProfileAt(approved, Regime.Mrv, to) is not { } mrvProfile) return RuleVersionMissing(Regime.Mrv, to);
        if (RegimeProfileAt(approved, Regime.Ets, to) is not { } etsProfile) return RuleVersionMissing(Regime.Ets, to);
        var rules = (Mrv: mrvProfile.Rules(), Ets: etsProfile.Rules());
        var automaticRows = sources
            .SelectMany(voyage => voyage.FuelEntries.Where(fuel => fuel.Mass > 0 && EmissionCalculator.Factors.ContainsKey(fuel.FuelKey)),
                (voyage, fuel) => CalculateAnnualRow(
                    new FuelLine(fuel.FuelKey, fuel.Mass!.Value, fuel.Machine, fuel.Category, fuel.RedII),
                    period, iceSources.Contains(voyage.Id),
                    fuel.PortActivity ?? voyage.PortActivity ?? (fuel.Category == InPortCategory ? "Port call" : "Voyage"), rules))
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
            row.Activity ?? row.Category!, rules, row));

        return new AnnualDetails(period, from, to, partial, discriminateIce, sourceIds,
            automaticRows.Concat(manualDetails).ToArray(), manualRows,
            sources.Any(voyage => voyage.DistanceNm.HasValue) ? sources.Sum(voyage => voyage.DistanceNm) : null,
            sources.Any(voyage => voyage.SeaHours.HasValue) ? sources.Sum(voyage => voyage.SeaHours) : null,
            MrvGwp: rules.Mrv.Gwp, EtsGwp: rules.Ets.Gwp);
    }

    private async Task<HashSet<Guid>> FindAnnualIceSourcesAsync(Guid[] sourceIds, CancellationToken token)
    {
        if (sourceIds.Length == 0) return [];

        var snapshots = await db.CalculationRecords.AsNoTracking()
            .Where(record => sourceIds.Contains(record.VoyageId) && record.Regime == Regime.Ets && record.IsCurrent)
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
        FuelLine line, int period, bool ice, string activity, (EmissionRules Mrv, EmissionRules Ets) rules, AnnualManualRow? manual = null)
    {
        var emissions = EmissionCalculator.Mrv(line, rules.Mrv);
        // ETS: gaz kütleleri ETS profilinin faktörleriyle, kapsam / geçiş / buz / GWP ETS profiliyle
        var ets = EmissionCalculator.EtsBreakdown(EmissionCalculator.Mrv(line, rules.Ets), line, period, ice, rules.Ets);
        return new AnnualEmissionRow(line.FuelKey, line.Mass, line.Machine, line.Category, activity,
            FuelConsumption, manual?.SourceType, manual?.SourceName, manual?.Diff, "Default",
            emissions.Co2e, ets.Co2e, emissions.Co2, manual is not null, AnnualGas.From(emissions), AnnualGas.From(ets));
    }
}
