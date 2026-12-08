using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Common;
using MrvTr.Domain;
using MrvTr.Domain.Emissions;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Administration;

/// <summary>Bir sürümün listedeki görünümü. <c>State</c>: Draft, PendingApproval, Rejected, Scheduled (onaylı, tarihi gelmedi), InForce, Superseded.</summary>
public sealed record RegimeProfileSummary(Guid Id, string Regime, int Version, string RuleVersion, string State, DateOnly ValidFrom, DateOnly? ValidTo,
    string? PreparedBy, DateTime? PreparedAt, string? ApprovedBy, DateTime? ApprovedAt, string? RejectReason, string? LegalBasis, string FactorSource,
    string MethodVersion);

public sealed record RegimeProfileList(IReadOnlyList<RegimeProfileSummary> Profiles);

public sealed record RegimeProfileDetail(RegimeProfileSummary Profile, decimal GwpCh4, decimal GwpN2o, EmissionRules.Parameters Parameters,
    bool CanEdit, bool CanApprove);

public sealed record ProfileChange(string Parameter, string? Old, string? New);

public sealed record ProfileDiff(Guid? BaseId, string? BaseRuleVersion, IReadOnlyList<ProfileChange> Changes);

public sealed record ImpactedReport(Guid Id, string Ship, int Period, string Regime, string Status, bool Locked);

/// <summary>Sürüm yürürlüğe girerse etkilenecek kayıtlar: başka bir sürümle hesaplanmış seferler ve dönemin raporları.</summary>
public sealed record ProfileImpact(int Voyages, int DraftReports, int LockedReports, IReadOnlyList<ImpactedReport> Reports);

/// <summary>Taslağın düzenlenebilen alanları.</summary>
public sealed record RegimeProfileUpdate(string? RuleVersion, DateOnly? ValidFrom, string? LegalBasis, string? FactorSource,
    decimal? GwpCh4, decimal? GwpN2o, EmissionRules.Parameters? Parameters);

public sealed record CreateProfileRequest(Regime Regime);

public sealed record RejectProfileRequest(string? Reason);

/// <summary>
/// Kural profili sürümleri (rapor Ek A.5; YG-081/082/083/044): hesap değerleri kod yazmadan, sürümlü ve iki kişinin onayıyla değişir.
/// Sistem yöneticisi bugün yürürlükteki sürümden kopyalayarak taslak açar, değerleri ve geçerlilik tarihini girer, onaya gönderir;
/// hazırlayandan FARKLI bir sistem yöneticisi karşılaştırmayı ve etki listesini görüp onaylar ya da gerekçeyle reddeder. Onaylı sürüm
/// değiştirilemez (yeni sürüm açılır); geçerlilik tarihi gelince yürürlüğe girer, eski sürüm silinmez ve eski tarihli faaliyetler ona
/// bağlı kalır. Geçmiş hesaplar kendiliğinden değişmez: geriye dönük sürümde taslak raporlar yeniden hesaplanır, kilitli raporlar
/// revizyon yolundan gider. Profil yalnız yazılımın desteklediği parametreleri alır (yeni yakıt / yöntem yazılım değişikliğidir).
/// </summary>
public sealed class RegimeProfileService(MrvTrDbContext db)
{
    private static string Who(Actor a) => a.User.UserName ?? a.User.Id;
    private static bool Admin(Actor a) => a.Organization.Type == OrganizationType.SistemYonetimi && !a.IsReadOnly;

    public static string StateOf(RegimeProfile p, IEnumerable<RegimeProfile> all, DateOnly today)
    {
        if (p.Status != ProfileStatus.Approved) return p.Status.ToString();
        if (p.ValidFrom > today) return "Scheduled";
        var inForce = Fleet.FleetService.RegimeProfileAt(all.Where(x => x.Approved), p.Regime, today);
        return inForce?.Id == p.Id ? "InForce" : "Superseded";
    }

    private static RegimeProfileSummary Summary(RegimeProfile p, IEnumerable<RegimeProfile> all) => new(
        p.Id, p.Regime.ToString(), p.Version, p.RuleVersion, StateOf(p, all, TurkeyTime.Today), p.ValidFrom, p.ValidTo,
        p.PreparedBy, p.PreparedAt, p.ApprovedBy, p.ApprovedAt, p.RejectReason, p.LegalBasis, p.FactorSource, p.MethodVersion);

    public async Task<Result<RegimeProfileList>> ListAsync(Actor actor, Regime? regime, CancellationToken token)
    {
        var all = await db.RegimeProfiles.AsNoTracking().ToListAsync(token);
        // taslak ve reddedilen sürümleri yalnız sistem yönetimi görür
        var visible = all.Where(p => Admin(actor) || p.Status == ProfileStatus.Approved).Where(p => regime is null || p.Regime == regime);
        return new RegimeProfileList([.. visible.OrderBy(p => p.Regime).ThenByDescending(p => p.ValidFrom).ThenByDescending(p => p.Version)
            .Select(p => Summary(p, all))]);
    }

    public async Task<Result<RegimeProfileDetail>> GetAsync(Actor actor, Guid id, CancellationToken token)
    {
        var all = await db.RegimeProfiles.AsNoTracking().ToListAsync(token);
        if (all.FirstOrDefault(x => x.Id == id) is not { } p || (!Admin(actor) && p.Status != ProfileStatus.Approved))
            return Error.NotFound("The rule version was not found.");
        var mine = p.PreparedBy == Who(actor);
        return new RegimeProfileDetail(Summary(p, all), p.GwpCh4, p.GwpN2o, p.Rules().ToParameters(),
            Admin(actor) && p.Status == ProfileStatus.Draft && mine,
            Admin(actor) && p.Status == ProfileStatus.PendingApproval && !mine);
    }

    /// <summary>Bir tarihte yürürlükteki onaylı sürüm (ekranlar hesap değerlerini buradan alır; kendi katsayı tablosu tutmaz).</summary>
    public async Task<Result<RegimeProfileDetail>> InForceAsync(Actor actor, Regime regime, DateOnly? date, CancellationToken token)
    {
        var at = date ?? TurkeyTime.Today;
        var approved = await db.RegimeProfiles.AsNoTracking().Where(p => p.Approved).ToListAsync(token);
        if (Fleet.FleetService.RegimeProfileAt(approved, regime, at) is not { } p) return Fleet.FleetService.RuleVersionMissing(regime, at);
        return await GetAsync(actor, p.Id, token);
    }

    /// <summary>Yeni taslak: bugün yürürlükteki sürümün kopyası (değerler, GWP, kaynak); sürüm numarası bir artar.</summary>
    public async Task<Result<RegimeProfileDetail>> CreateDraftAsync(Actor actor, CreateProfileRequest req, CancellationToken token)
    {
        if (!Admin(actor)) return Error.Forbidden();
        if (!Enum.IsDefined(req.Regime) || req.Regime is not (Regime.Mrv or Regime.Ets or Regime.Dcs))
            return Error.Invalid("Choose the MRV, ETS or DCS regime.");
        var all = await db.RegimeProfiles.Where(p => p.Regime == req.Regime).ToListAsync(token);
        var source = Fleet.FleetService.RegimeProfileAt(all.Where(p => p.Approved), req.Regime, TurkeyTime.Today)
            ?? all.Where(p => p.Approved).OrderByDescending(p => p.ValidFrom).FirstOrDefault();
        var version = (all.Count == 0 ? 0 : all.Max(p => p.Version)) + 1;
        var draft = new RegimeProfile
        {
            Regime = req.Regime, Version = version, RuleVersion = $"{req.Regime.ToString().ToUpperInvariant()}-v{version}",
            MethodVersion = source?.MethodVersion ?? "EmissionCalculator-1.0", FactorSource = source?.FactorSource ?? "",
            GwpCh4 = source?.GwpCh4 ?? EmissionCalculator.GwpCh4, GwpN2o = source?.GwpN2o ?? EmissionCalculator.GwpN2o,
            ParametersJson = (source?.Rules() ?? EmissionRules.Default).ToJson(),
            ValidFrom = new DateOnly(TurkeyTime.Today.Year + 1, 1, 1), Status = ProfileStatus.Draft, Approved = false,
            PreparedBy = Who(actor), PreparedAt = DateTime.UtcNow,
        };
        db.RegimeProfiles.Add(draft);
        await db.SaveChangesAsync(token);
        return await GetAsync(actor, draft.Id, token);
    }

    public async Task<Result<RegimeProfileDetail>> UpdateDraftAsync(Actor actor, Guid id, RegimeProfileUpdate req, CancellationToken token)
    {
        if (!Admin(actor)) return Error.Forbidden();
        var p = await db.RegimeProfiles.FirstOrDefaultAsync(x => x.Id == id, token);
        if (p is null) return Error.NotFound("The rule version was not found.");
        if (p.Status != ProfileStatus.Draft) return Error.Conflict("An approved or submitted rule version cannot be changed; open a new version.", ErrorCodes.RecordLocked);
        if (p.PreparedBy != Who(actor)) return Error.Forbidden("Only the person who prepared the draft can edit it.");

        var ruleVersion = (req.RuleVersion ?? p.RuleVersion).Trim();
        if (ruleVersion.Length is 0 or > 40) return Error.Invalid("Enter a rule version name (at most 40 characters).");
        if (await db.RegimeProfiles.AnyAsync(x => x.Id != id && x.Regime == p.Regime && x.RuleVersion == ruleVersion, token))
            return Error.Conflict($"The rule version name {ruleVersion} is already used.");
        var validFrom = req.ValidFrom ?? p.ValidFrom;
        if (validFrom < new DateOnly(2018, 1, 1) || validFrom > new DateOnly(2100, 12, 31)) return Error.Invalid("The valid-from date must be between 2018 and 2100.");
        if ((req.LegalBasis ?? "").Trim().Length > 500 || (req.FactorSource ?? "").Trim().Length > 120) return Error.Invalid("The legal basis or factor source is too long.");
        var gwpCh4 = req.GwpCh4 ?? p.GwpCh4;
        var gwpN2o = req.GwpN2o ?? p.GwpN2o;
        if (gwpCh4 is <= 0 or > 100_000 || gwpN2o is <= 0 or > 100_000) return Error.Invalid("GWP values must be positive.");
        if (req.Parameters is { } parameters && Validate(parameters) is { } problem) return Error.Invalid(problem);

        p.RuleVersion = ruleVersion;
        p.ValidFrom = validFrom;
        p.LegalBasis = string.IsNullOrWhiteSpace(req.LegalBasis) ? p.LegalBasis : req.LegalBasis.Trim();
        p.FactorSource = string.IsNullOrWhiteSpace(req.FactorSource) ? p.FactorSource : req.FactorSource.Trim();
        p.GwpCh4 = gwpCh4;
        p.GwpN2o = gwpN2o;
        if (req.Parameters is not null) p.ParametersJson = System.Text.Json.JsonSerializer.Serialize(req.Parameters, EmissionRules.Json);
        await db.SaveChangesAsync(token);
        return await GetAsync(actor, id, token);
    }

    /// <summary>
    /// Profil yalnız yazılımın desteklediği parametreleri alır (YG-082): yakıt, makine ve kategori listesi yazılımınkiyle aynı;
    /// değerler mevzuatın izin verdiği aralıkta. Uymayan değişiklik yazılım ekibine gider.
    /// </summary>
    public static string? Validate(EmissionRules.Parameters p)
    {
        var d = EmissionRules.Default;
        if (!p.Fuels.Keys.ToHashSet().SetEquals(d.Fuels.Keys)) return "The fuel list is defined by the software; only the factor values can be changed.";
        if (!p.MethaneSlip.Keys.ToHashSet().SetEquals(d.MethaneSlip.Keys)) return "The machine list is defined by the software; only the methane slip values can be changed.";
        if (!p.Coverage.Keys.ToHashSet().SetEquals(d.Coverage.Keys)) return "The scope categories are defined by the software; only the coverage rates can be changed.";
        foreach (var (key, f) in p.Fuels)
        {
            if (f.Methane != d.Fuels[key].Methane) return $"{key}: whether the fuel is methane based is defined by the software.";
            if (f.Co2 is <= 0 or > 10 || f.Ch4 is < 0 or > 1 || f.N2o is < 0 or > 1) return $"{key}: emission factors must be between 0 and 10 t per t of fuel (CH₄ and N₂O at most 1).";
            if (string.IsNullOrWhiteSpace(f.Label) || f.Label.Length > 100) return $"{key}: enter a fuel name (at most 100 characters).";
        }
        if (p.MethaneSlip.Values.Any(v => v is < 0 or > 100)) return "Methane slip must be between 0 and 100 %.";
        if (p.Coverage.Values.Any(v => v is < 0 or > 1)) return "Coverage rates must be between 0 and 1.";
        if (p.PhaseIn.Count == 0) return "Enter at least one phase-in rate.";
        foreach (var (year, rate) in p.PhaseIn)
            if (!int.TryParse(year, NumberStyles.None, CultureInfo.InvariantCulture, out var y) || y is < 2000 or > 2100 || rate is < 0 or > 1)
                return "Phase-in rates are given per year (2000–2100) and must be between 0 and 1.";
        if (p.NonCo2FromYear is < 2000 or > 2100) return "The year from which CH₄ and N₂O are included must be between 2000 and 2100.";
        if (p.IceFactor is <= 0 or > 1) return "The ice class factor must be greater than 0 and at most 1.";
        return null;
    }

    public async Task<Result<RegimeProfileDetail>> SubmitAsync(Actor actor, Guid id, CancellationToken token)
    {
        if (!Admin(actor)) return Error.Forbidden();
        var p = await db.RegimeProfiles.FirstOrDefaultAsync(x => x.Id == id, token);
        if (p is null) return Error.NotFound("The rule version was not found.");
        if (p.Status != ProfileStatus.Draft) return Error.Conflict("Only a draft can be submitted for approval.");
        if (p.PreparedBy != Who(actor)) return Error.Forbidden("Only the person who prepared the draft can submit it.");
        p.Status = ProfileStatus.PendingApproval;
        p.PreparedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(token);
        return await GetAsync(actor, id, token);
    }

    public async Task<Result<RegimeProfileDetail>> ApproveAsync(Actor actor, Guid id, CancellationToken token)
    {
        if (!Admin(actor)) return Error.Forbidden();
        var p = await db.RegimeProfiles.FirstOrDefaultAsync(x => x.Id == id, token);
        if (p is null) return Error.NotFound("The rule version was not found.");
        if (p.Status != ProfileStatus.PendingApproval) return Error.Conflict("Only a rule version pending approval can be approved.");
        // iki kişili onay (YG-081): hazırlayan kendi taslağını onaylayamaz
        if (p.PreparedBy == Who(actor)) return Error.Forbidden("The person who prepared a rule version cannot approve it.");
        if (await db.RegimeProfiles.AnyAsync(x => x.Id != id && x.Regime == p.Regime && x.Approved && x.ValidFrom == p.ValidFrom, token))
            return Error.Conflict($"Another approved {p.Regime.ToString().ToUpperInvariant()} rule version is valid from {p.ValidFrom:dd.MM.yyyy}; only one version can be in force on a date.");
        p.Status = ProfileStatus.Approved;
        p.Approved = true;
        p.ApprovedBy = Who(actor);
        p.ApprovedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(token);
        return await GetAsync(actor, id, token);
    }

    public async Task<Result<RegimeProfileDetail>> RejectAsync(Actor actor, Guid id, RejectProfileRequest req, CancellationToken token)
    {
        if (!Admin(actor)) return Error.Forbidden();
        var p = await db.RegimeProfiles.FirstOrDefaultAsync(x => x.Id == id, token);
        if (p is null) return Error.NotFound("The rule version was not found.");
        if (p.Status != ProfileStatus.PendingApproval) return Error.Conflict("Only a rule version pending approval can be rejected.");
        if (p.PreparedBy == Who(actor)) return Error.Forbidden("The person who prepared a rule version cannot reject it.");
        var reason = (req.Reason ?? "").Trim();
        if (reason.Length is 0 or > 1000) return Error.Invalid("Enter the reason for the rejection (at most 1000 characters).");
        p.Status = ProfileStatus.Rejected;
        p.RejectReason = reason;
        p.ApprovedBy = Who(actor);
        p.ApprovedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(token);
        return await GetAsync(actor, id, token);
    }

    /// <summary>Karşılaştırma: sürüm, geçerlilik tarihinden önce yürürlükte olan sürümle (yalnız değişen değerler).</summary>
    public async Task<Result<ProfileDiff>> DiffAsync(Actor actor, Guid id, CancellationToken token)
    {
        if (!Admin(actor)) return Error.Forbidden();
        var all = await db.RegimeProfiles.AsNoTracking().ToListAsync(token);
        if (all.FirstOrDefault(x => x.Id == id) is not { } p) return Error.NotFound("The rule version was not found.");
        var others = all.Where(x => x.Id != id && x.Approved && x.Regime == p.Regime).ToList();
        var basis = Fleet.FleetService.RegimeProfileAt(others, p.Regime, p.ValidFrom.AddDays(-1))
            ?? Fleet.FleetService.RegimeProfileAt(others, p.Regime, p.ValidFrom)
            ?? others.OrderByDescending(x => x.ValidFrom).FirstOrDefault();
        var changes = new List<ProfileChange>();
        static string N(decimal v) => v.ToString("0.#########", CultureInfo.InvariantCulture);
        void Compare(string name, string? a, string? b) { if (a != b) changes.Add(new ProfileChange(name, a, b)); }
        var mine = p.Rules().ToParameters();
        var theirs = basis?.Rules().ToParameters();
        Compare("gwp.CH4", basis is null ? null : N(basis.GwpCh4), N(p.GwpCh4));
        Compare("gwp.N2O", basis is null ? null : N(basis.GwpN2o), N(p.GwpN2o));
        foreach (var (key, f) in mine.Fuels)
        {
            var o = theirs?.Fuels.GetValueOrDefault(key);
            Compare($"fuels.{key}.label", o?.Label, f.Label);
            Compare($"fuels.{key}.CO2", o is null ? null : N(o.Co2), N(f.Co2));
            Compare($"fuels.{key}.CH4", o is null ? null : N(o.Ch4), N(f.Ch4));
            Compare($"fuels.{key}.N2O", o is null ? null : N(o.N2o), N(f.N2o));
        }
        foreach (var (key, v) in mine.MethaneSlip) Compare($"methaneSlip.{key}", theirs?.MethaneSlip.TryGetValue(key, out var o) == true ? N(o) : null, N(v));
        foreach (var (key, v) in mine.Coverage) Compare($"coverage.{key}", theirs?.Coverage.TryGetValue(key, out var o) == true ? N(o) : null, N(v));
        foreach (var year in mine.PhaseIn.Keys.Union(theirs?.PhaseIn.Keys.AsEnumerable() ?? []).Order())
            Compare($"phaseIn.{year}", theirs?.PhaseIn.TryGetValue(year, out var o) == true ? N(o) : null, mine.PhaseIn.TryGetValue(year, out var v) ? N(v) : null);
        Compare("nonCo2FromYear", theirs?.NonCo2FromYear.ToString(CultureInfo.InvariantCulture), mine.NonCo2FromYear.ToString(CultureInfo.InvariantCulture));
        Compare("iceFactor", theirs is null ? null : N(theirs.IceFactor), N(mine.IceFactor));
        Compare("validFrom", basis?.ValidFrom.ToString("yyyy-MM-dd"), p.ValidFrom.ToString("yyyy-MM-dd"));
        return new ProfileDiff(basis?.Id, basis?.RuleVersion, changes);
    }

    /// <summary>
    /// Etki listesi: sürüm yürürlüğe girerse (geçerlilik tarihinden bir sonraki sürüme kadar) başka bir sürümle hesaplanmış seferler ve
    /// dönemin raporları. Hiçbir hesap kendiliğinden değişmez: taslak raporlar yeniden hesaplanır, kilitli raporlar revizyon yolundan gider.
    /// </summary>
    public async Task<Result<ProfileImpact>> ImpactAsync(Actor actor, Guid id, CancellationToken token)
    {
        if (!Admin(actor)) return Error.Forbidden();
        var all = await db.RegimeProfiles.AsNoTracking().ToListAsync(token);
        if (all.FirstOrDefault(x => x.Id == id) is not { } p) return Error.NotFound("The rule version was not found.");
        var until = all.Where(x => x.Id != id && x.Approved && x.Regime == p.Regime && x.ValidFrom > p.ValidFrom).Select(x => (DateOnly?)x.ValidFrom).Min();
        var voyages = await db.CalculationRecords.AsNoTracking()
            .Where(c => c.IsCurrent && c.Regime == p.Regime && c.RegimeProfileId != id && c.Voyage.ArrivalDate >= p.ValidFrom && (until == null || c.Voyage.ArrivalDate < until))
            .Select(c => c.VoyageId).Distinct().CountAsync(token);
        // MRV ve ETS rakamları MRV raporunda; DCS'nin raporu yok
        var reportRegime = p.Regime is Regime.Mrv or Regime.Ets ? Regime.Mrv : (Regime?)null;
        var reports = reportRegime is null ? [] : await db.EmissionReports.AsNoTracking()
            .Where(r => r.Regime == reportRegime && r.Period >= p.ValidFrom.Year && (until == null || r.Period <= until.Value.Year))
            .OrderBy(r => r.Period).Select(r => new { r.Id, Ship = r.Ship.Name, r.Period, r.Regime, r.Status }).ToListAsync(token);
        var list = reports.Select(r => new ImpactedReport(r.Id, r.Ship, r.Period, r.Regime.ToString(), r.Status.ToString(),
            r.Status is not (EmissionReportStatus.Taslak or EmissionReportStatus.DuzeltmeIstendi))).ToList();
        return new ProfileImpact(voyages, list.Count(r => !r.Locked), list.Count(r => r.Locked), [.. list.Take(50)]);
    }
}
