using MrvTr.Application.Annual;
using MrvTr.Application.Common;
using MrvTr.Application.Messaging;
using MrvTr.Application.Reports;
using MrvTr.Infrastructure.Email;
using MrvTr.Application.Messaging;
using MrvTr.Infrastructure.Email;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Domain.Activity;
using MrvTr.Domain.Emissions;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Fleet;

/// <summary>
/// Filo yönetimi — yalnız ŞİRKET çalışma alanı, yalnız KENDİ gemileri (rapor Tablo 41, YG-011…020).
/// Erişim ilişkisi zamanlıdır: bir dönemi/atamayı açıp kapatmak, ilgili kurumun gördüğü veriyi
/// ANINDA değiştirir (M2 kabul: "atama/dönem değişince erişim değişir").
///  • Sorumluluk dönemi (gemi × şirket × tarih) — kayıt/bırakma/şirket değişimi
///  • Doğrulayıcı ataması (gemi × doğrulayıcı × rejim) — yalnız o rejimde AKTİF 'Yetkili' kuruluş atanabilir
/// Yazma işlemleri Salt Okuyucu'ya kapalıdır (rapor Tablo 40).
/// </summary>
public sealed partial class FleetService(MrvTrDbContext db, EmailSender mail, MessageBoard board, PortCatalog ports)
{
    private static Result<object> Ok(object value) => Result<object>.Success(value);
    private static Result<object> CreatedAt(string location, object body) => Result<object>.Success(new Common.CreatedAt(location, body));

    private static string ScopeText(LegalScope s) => s == LegalScope.FuelEu ? "Fuel EU" : "MRV/ETS";
    private static string ScopesText(IEnumerable<LegalScope> s) => string.Join(" and ", s.Distinct().OrderBy(x => x).Select(ScopeText));
    private static string ScopesTextTr(IEnumerable<LegalScope> s) => string.Join(" ve ", s.Distinct().OrderBy(x => x).Select(ScopeText));
    private static MrvTr.Infrastructure.Email.EmailSender.L MailFooter => MrvTr.Infrastructure.Email.EmailSender.AutoFooter;

    private const string InPortCategory = "Within port";
    private static DateOnly Today => TurkeyTime.Today;

    public record RegisterShipRequest(string Imo, string Name, string? ShipType, string? Flag, DateOnly? EffectiveDate = null, List<LegalScope>? Scopes = null,
        string? Nature = null, string? CompanyName = null);
    public record WrongCompanyRequest(List<LegalScope>? Scopes, bool Notify = true);
    public record ShipNatureRequest(LegalScope Scope, string? Nature, string? CompanyName);

    // --- Gemi › Company › Edit: kapsamın "Nature of the Company" ve sorumlu şirket adı (sorumluluk kaydında) ---
    public async Task<Result<object>> SetShipNature(Actor actor, string imo, ShipNatureRequest req)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;
        var rp = await db.ResponsibilityPeriods.FirstOrDefaultAsync(x => x.Ship.Imo == imo && x.CompanyId == org!.Id && x.Scope == req.Scope
            && x.StartDate <= Today && (x.EndDate == null || x.EndDate > Today));
        if (rp is null) return Error.NotFound("The ship is not in your fleet for this legal scope.");
        var nature = (req.Nature ?? "").Trim();
        rp.Nature = nature == "" ? null : nature.Length > 100 ? nature[..100] : nature;
        if (!string.IsNullOrWhiteSpace(req.CompanyName)) rp.CompanyName = req.CompanyName.Trim().Length > 200 ? req.CompanyName.Trim()[..200] : req.CompanyName.Trim();
        await db.SaveChangesAsync();
        return Ok(new { nature = rp.Nature, company = rp.CompanyName });
    }
    public record ShipsNotFoundRequest(List<string>? Imos);

    // --- THETIS Add ship preview › "Report ships not found": sistem yöneticisine bildirilir ---
    public async Task<Result<object>> ReportShipsNotFound(Actor actor, ShipsNotFoundRequest req)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;
        var imos = (req.Imos ?? []).Select(x => (x ?? "").Trim()).Where(x => x.Length is >= 7 and <= 10 && x.All(char.IsDigit)).Distinct().Take(500).ToList();
        if (imos.Count == 0) return Error.BadRequest("No ships to report.");
        var me = actor.User;
        var admins = await db.Users.Where(u => u.Email != null && db.Organizations.Any(o => o.Id == u.OrganizationId && o.Type == OrganizationType.SistemYonetimi))
            .Select(u => u.Email!).ToListAsync();
        var text = $"Ships not found reported by company {org!.Name}";
        var textTr = $"{org.Name} şirketi bulunamayan gemileri bildirdi";
        var who = $"{System.Net.WebUtility.HtmlEncode(me?.FullName ?? me?.UserName ?? "")}, {System.Net.WebUtility.HtmlEncode(me?.Email ?? "")}";
        var body = new MrvTr.Infrastructure.Email.EmailSender.L(
            $"<p>{System.Net.WebUtility.HtmlEncode(text)} ({who}). Please follow up.</p><p>IMO numbers: {string.Join(", ", imos)}</p>",
            $"<p>{System.Net.WebUtility.HtmlEncode(textTr)} ({who}). Lütfen gerekeni yapınız.</p><p>IMO numaraları: {string.Join(", ", imos)}</p>") + MailFooter;
        foreach (var a in admins) await mail.SendAsync(a, new("[MRV-TR] " + text, "[MRV-TR] " + textTr), body);
        await board.ToEmailsAsync(admins, MessageLevel.Warning, $"{text}: {string.Join(", ", imos)}.");
        return Ok(new { message = "Ships not found were reported to the System Administrator for follow-up actions", imos });
    }
    public record ReleaseShipRequest(LegalScope? Scope = null);
    public record ShipParticularsRequest(string? Name, string? ShipType, string? Flag, System.Text.Json.JsonElement? Particulars);

    // --- THETIS C09 "Update ship particulars": gemi sayfası › Ship › Edit → Ship Particulars / Owner ---
    // Geminin aktif sorumlusu olan şirket günceller; Name, Ship type, Flag ve Ice Class zorunlu, Owner'da Name ve Address zorunlu.
    public async Task<Result<object>> UpdateParticulars(Actor actor, string imo, ShipParticularsRequest req)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;
        var ship = await db.Ships.FirstOrDefaultAsync(s => s.Imo == imo);
        if (ship is null) return Error.NotFound();
        bool holder = await db.ResponsibilityPeriods.AnyAsync(rp => rp.ShipId == ship.Id && rp.CompanyId == org!.Id
            && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (!holder) return Error.Forbidden();
        string T(string? v) => (v ?? "").Trim();
        var missing = new List<string>();
        if (T(req.Name) == "") missing.Add("Name");
        if (T(req.ShipType) == "") missing.Add("Ship type");
        if (T(req.Flag) == "") missing.Add("Flag");
        string P(string obj, string key) => req.Particulars is { ValueKind: System.Text.Json.JsonValueKind.Object } p
            && p.TryGetProperty(obj, out var o) && o.ValueKind == System.Text.Json.JsonValueKind.Object
            && o.TryGetProperty(key, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString()!.Trim() : "";
        if (P("ship", "ice") == "") missing.Add("Ice Class");
        if (P("owner", "name") == "") missing.Add("Owner name");
        if (P("owner", "address") == "") missing.Add("Owner address");
        if (missing.Count > 0) return Error.BadRequest("Please fill in the mandatory fields: " + string.Join(", ", missing));
        if (T(req.Name).Length > 200 || T(req.ShipType).Length > 100 || T(req.Flag).Length > 100)
            return Error.BadRequest("One or more fields are too long.");
        // Künye sütunlara yazılır; sayılar ve uzunluklar sunucuda doğrulanır (KK-011)
        if (ShipParticulars.Apply(ship, req.Particulars) is { } invalid) return invalid;
        ship.Name = T(req.Name); ship.ShipType = T(req.ShipType); ship.Flag = T(req.Flag);
        await db.SaveChangesAsync();
        return Ok(new { ship.Imo, ship.Name, ship.ShipType, ship.Flag, particulars = ShipParticulars.ToJson(ship) });
    }
    public record AssignVerifierRequest(Guid VerifierId, Regime Regime);
    public record RegimeRequest(Regime Regime);

    /// <summary>Filo işlemleri yalnız şirket kullanıcısına (salt okuyucu değil) açık.</summary>
    private static (Organization? org, Error? error) Company(Actor actor)
    {
        if (actor.IsReadOnly) return (null, Error.Forbidden()); // salt okuyucu yazamaz (Tablo 40)
        if (actor.Organization.Type != OrganizationType.Sirket) return (null, Error.Forbidden());
        return (actor.Organization, null);
    }

    // --- Kendi filom: aktif gemiler + aktif doğrulayıcı atamaları ---
    public async Task<Result<FleetList>> MyFleet(Actor actor)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;

        var mine = await db.ResponsibilityPeriods
            .Where(rp => rp.CompanyId == org!.Id && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today))
            .Select(rp => new { rp.ShipId, rp.Scope, rp.StartDate }).ToListAsync();
        var shipIds = mine.Select(m => m.ShipId).Distinct().ToList();

        var ships = await db.Ships.Where(s => shipIds.Contains(s.Id)).OrderBy(s => s.Imo).ToListAsync();
        // THETIS: Company sütunu her kapsamı üstlenen şirketi gösterir (kapsamlar farklı şirketlerde olabilir)
        var holders = await db.ResponsibilityPeriods
            .Where(rp => shipIds.Contains(rp.ShipId) && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today))
            .Select(rp => new { rp.ShipId, rp.Scope, rp.CompanyId, company = rp.CompanyName ?? rp.Company.Name, rp.StartDate, rp.Nature }).ToListAsync();
        var details = await CompanyDetails.LoadAsync(db, holders.Select(h => (h.CompanyId, h.company)));

        var assignments = await db.VerifierAssignments
            .Where(a => shipIds.Contains(a.ShipId) && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today))
            .Select(a => new { a.Id, a.ShipId, a.VerifierId, VerifierName = a.Verifier.Name, a.Regime, a.StartDate })
            .ToListAsync();

        var result = ships.Select(s =>
        {
            var myScopes = mine.Where(m => m.ShipId == s.Id).Select(m => m.Scope).Distinct().ToList();
            return new FleetShip(s.Id, s.Imo, s.Name, s.ShipType, s.Flag, ShipParticulars.ToJson(s),
                [.. myScopes.Select(x => x.ToString())],
                [.. holders.Where(h => h.ShipId == s.Id).Select(h => new ScopeCompany(h.Scope.ToString(), h.company, h.CompanyId == org!.Id,
                    h.StartDate, h.Nature, details.GetValueOrDefault((h.CompanyId, h.company))))],
                // doğrulayıcılar yalnız şirketin üstlendiği kapsamlarda görünür
                [.. assignments.Where(a => a.ShipId == s.Id && myScopes.Contains(LegalScopes.Of(a.Regime)))
                    .Select(a => new FleetAssignment(a.Id, a.VerifierId, a.VerifierName, a.Regime, a.StartDate))]);
        }).ToList();

        // THETIS: filodan çıkarılan gemiler "In Fleet = No" ile görüntülenmeye devam eder (işlenmiş veriler)
        var formerIds = await db.ResponsibilityPeriods
            .Where(rp => rp.CompanyId == org!.Id && rp.EndDate != null && rp.EndDate <= Today && !shipIds.Contains(rp.ShipId))
            .Select(rp => rp.ShipId).Distinct().ToListAsync();
        var formerShips = (await db.Ships.Where(s => formerIds.Contains(s.Id)).OrderBy(s => s.Imo).ToListAsync())
            .Select(s => new FleetShipSummary(s.Id, s.Imo, s.Name, s.ShipType, s.Flag, ShipParticulars.ToJson(s))).ToList();

        return new FleetList(ships.Count, result, formerShips);
    }

    // --- Atanabilir doğrulayıcılar: o an AKTİF 'Yetkili' kuruluşlar (+ hangi rejimlerde) ---
    public async Task<Result<object>> AuthorizedVerifiers(Actor actor)
    {
        var (_, error) = Company(actor);
        if (error is not null) return error;

        var auths = await db.VerifierAuthorizations
            .Where(va => (va.Status == VerifierAuthorizationStatus.Yetkili || va.Status == VerifierAuthorizationStatus.Basvuruldu)
                && va.StartDate <= Today && (va.EndDate == null || va.EndDate > Today))
            .Select(va => new { va.VerifierId, va.Verifier, va.Regime, va.Status })
            .ToListAsync();

        // THETIS "Registered By": doğrulayıcı kurumunu kaydeden (ilk) kullanıcı — ad (e-posta)
        var ids = auths.Select(a => a.VerifierId).Distinct().ToList();
        var registrars = await db.Users.Where(u => ids.Contains(u.OrganizationId))
            .OrderBy(u => u.UserName).Select(u => new { u.OrganizationId, u.FullName, u.UserName, u.Email }).ToListAsync();
        var verifiers = auths
            .GroupBy(a => a.VerifierId)
            .Select(g =>
            {
                var v = g.First().Verifier;
                var r = registrars.FirstOrDefault(u => u.OrganizationId == v.Id);
                return new
                {
                    id = v.Id, name = v.Name, regimes = g.Select(x => x.Regime).ToList(),
                    number = v.ImoCompanyNumber, address = v.Address, city = v.City, country = v.Country,
                    principalPlace = v.PrincipalPlaceOfBusiness, nab = v.Nab, accreditationNumber = v.AccreditationNumber,
                    accreditation = g.Any(x => x.Status == VerifierAuthorizationStatus.Yetkili) ? "Accredited" : "Pending",
                    registeredBy = r is null ? null : $"{r.FullName ?? r.UserName}{(string.IsNullOrEmpty(r.Email) ? "" : $" ({r.Email})")}",
                };
            });

        return Ok(new { verifiers });
    }

    internal static readonly string[] ShipTypes = ["Bulk carrier", "Chemical tanker", "Combination carrier", "Container ship",
        "Container/ro-ro cargo ship", "Gas carrier", "General cargo ship", "LNG carrier", "Oil tanker", "Other ship types",
        "Passenger ship", "Refrigerated cargo carrier", "Ro-pax ship", "Ro-ro ship", "Vehicle carrier"];

    // --- Gemiyi filoya kaydet (yeni sorumluluk dönemi; şirket değişimi dahil) ---
    public async Task<Result<object>> RegisterShip(Actor actor, RegisterShipRequest req)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;

        var imo = (req.Imo ?? "").Trim();
        if (imo.Length is < 7 or > 10 || !imo.All(char.IsDigit))
            return Error.BadRequest("Invalid IMO number (7–10 digits).");
        if (string.IsNullOrWhiteSpace(req.Name))
            return Error.BadRequest("Ship name is required.");

        // H15: gemi tipi serbest metin değil, THETIS listesinden
        if (!string.IsNullOrWhiteSpace(req.ShipType) && !ShipTypes.Contains(req.ShipType.Trim()))
            return Error.Invalid($"Unknown ship type '{req.ShipType}'. Choose one of: {string.Join(", ", ShipTypes)}.");
        var scopes = (req.Scopes is { Count: > 0 } ? req.Scopes : LegalScopes.All.ToList()).Distinct().ToList();
        var ship = await db.Ships.FirstOrDefaultAsync(s => s.Imo == imo);
        if (ship is not null)
        {
            // Her kapsamda aynı anda tek sorumlu şirket: o kapsamda aktif dönem varsa reddet (önce bırakılmalı)
            bool activeElsewhere = await db.ResponsibilityPeriods.AnyAsync(rp =>
                rp.ShipId == ship.Id && scopes.Contains(rp.Scope) && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
            if (activeElsewhere)
                return Error.Conflict("This ship is currently in another active responsibility period for the selected scope.");
        }
        else
        {
            ship = new Ship { Imo = imo, Name = req.Name.Trim(), ShipType = req.ShipType?.Trim(), Flag = req.Flag?.Trim() };
            db.Ships.Add(ship);
        }

        // Ship and Company effect date (THETIS): geçmiş bir tarih olabilir; gelecekte olamaz (dönem aktif olmalı)
        var start = req.EffectiveDate ?? Today;
        if (start > Today) return Error.BadRequest("Effect date cannot be in the future.");
        // B22: devir tarihi önceki şirketin sorumluluk dönemiyle çakışamaz (aynı gün iki sorumlu şirket olmaz)
        var overlapEnd = await db.ResponsibilityPeriods.Where(rp => rp.ShipId == ship.Id && scopes.Contains(rp.Scope)
                && rp.EndDate != null && rp.EndDate > start)
            .MaxAsync(rp => rp.EndDate);
        if (overlapEnd is { } prevEnd)
            return Error.Conflict($"Ship and Company effect date overlaps the previous company's responsibility period, which ended on {prevEnd:dd-MM-yyyy}. Please choose a date on or after {prevEnd:dd-MM-yyyy}.");
        var nature = string.IsNullOrWhiteSpace(req.Nature) ? null : req.Nature.Trim();
        if (nature is { Length: > 100 }) return Error.BadRequest("Nature of the Company is too long.");
        var companyName = string.IsNullOrWhiteSpace(req.CompanyName) ? null : req.CompanyName.Trim();
        if (companyName is { Length: > 200 }) return Error.BadRequest("Company name is too long.");
        foreach (var scope in scopes)
            db.ResponsibilityPeriods.Add(new ResponsibilityPeriod { Ship = ship, CompanyId = org!.Id, StartDate = start, Scope = scope, Nature = nature, CompanyName = companyName });
        await db.SaveChangesAsync();
        return CreatedAt($"/api/fleet/ships/{ship.Imo}", new { ship.Id, ship.Imo, ship.Name });
    }

    // --- Add ship: IMO ile ara (THETIS) → gemi bilgisi + önceki şirketin doğrulanmış kısmi raporu var mı ---
    public async Task<Result<object>> LookupShip(Actor actor, string imo)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;
        var ship = await db.Ships.AsNoTracking().FirstOrDefaultAsync(s => s.Imo == imo);
        if (ship is null) return Ok(new { found = false });
        // kapsam bazında aktif sahipler: boş kapsam varsa gemi o kapsamda eklenebilir
        var holders = await db.ResponsibilityPeriods.Where(rp =>
            rp.ShipId == ship.Id && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today))
            .Select(rp => new { rp.Scope, rp.CompanyId, company = rp.CompanyName ?? rp.Company.Name, rp.Nature }).ToListAsync();
        var freeScopes = LegalScopes.All.Where(sc => holders.All(h => h.Scope != sc)).Select(sc => sc.ToString()).ToList();
        // THETIS Add ship preview: başka şirketin aktif sahip olduğu kapsamlar (ISM Company / Shipowner sütunları, Comments, Report ship in wrong company)
        var claims = holders.Where(h => h.CompanyId != org!.Id)
            .Select(h => new { scope = h.Scope.ToString(), h.company, nature = h.Nature }).ToList();
        var myScopes = holders.Where(h => h.CompanyId == org!.Id).Select(h => h.Scope.ToString()).ToList();
        bool active = freeScopes.Count == 0;
        bool inMyFleet = LegalScopes.All.All(sc => holders.Any(h => h.Scope == sc && h.CompanyId == org!.Id));
        var partialReports = await db.EmissionReports.AsNoTracking()
            .Where(r => r.ShipId == ship.Id && r.CompanyId != org!.Id && r.Regime == Regime.Mrv &&
                (r.Status == MrvTr.Domain.Reporting.EmissionReportStatus.Dogrulandi || r.Status == MrvTr.Domain.Reporting.EmissionReportStatus.IdareyeSunuldu ||
                 r.Status == MrvTr.Domain.Reporting.EmissionReportStatus.IdariKararVerildi))
            .Select(r => new { r.Period, r.CompanyId, company = r.Company.Name, status = r.Status.ToString() }).ToListAsync();
        // kısmi raporun tarih aralığı (Confirm addition of ship: "2024 (from 01/01 to 15/05)")
        var periods = partialReports.Select(r => r.Period).ToList();
        var annual = await db.AnnualEmissions.AsNoTracking()
            .Where(a => a.ShipId == ship.Id && a.CompanyId != org!.Id && periods.Contains(a.Period)).ToListAsync();
        var partials = partialReports.Select(r =>
        {
            var rec = annual.FirstOrDefault(a => a.CompanyId == r.CompanyId && a.Period == r.Period);
            var range = rec is null ? ((DateOnly, DateOnly, bool)?)null : MrvTr.Application.Annual.AnnualRecords.Range(rec);
            return new { r.Period, r.company, r.status, fromDate = range?.Item1, toDate = range?.Item2 };
        }).ToList();
        // Add ship preview: ISM Company sütunu = geminin son sorumlu şirketi
        var last = await db.ResponsibilityPeriods.AsNoTracking().Where(rp => rp.ShipId == ship.Id)
            .OrderByDescending(rp => rp.StartDate).Select(rp => new { rp.Company.Name, rp.CompanyId, rp.EndDate }).FirstOrDefaultAsync();
        return Ok(new { found = true, ship.Imo, ship.Name, ship.ShipType, ship.Flag, inActiveFleet = active,
            inMyFleet, freeScopes, claims, myScopes, lastCompany = last?.Name, lastEndDate = last?.EndDate, partialReports = partials });
    }

    // --- THETIS Add ship › Actions › "Report ship in wrong company for MRV/ETS | Fuel EU | MRV/ETS and Fuel EU" ---
    // Kapsamın şu anki sahibinin kullanıcılarına e-posta gider; "Notify me" seçilirse gemi bırakıldığında talep edene e-posta gider.
    public async Task<Result<object>> ReportWrongCompany(Actor actor, string imo, WrongCompanyRequest req)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;
        var me = actor.User;
        var ship = await db.Ships.FirstOrDefaultAsync(s => s.Imo == imo);
        if (ship is null) return Error.NotFound("Ship not found.");
        var scopes = (req.Scopes is { Count: > 0 } ? req.Scopes : LegalScopes.All.ToList()).Distinct().ToList();
        var holders = await db.ResponsibilityPeriods.Where(rp => rp.ShipId == ship.Id && scopes.Contains(rp.Scope) && rp.CompanyId != org!.Id
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today))
            .Select(rp => new { rp.Scope, rp.CompanyId }).ToListAsync();
        if (holders.Count == 0) return Error.Conflict("The ship is not claimed by another company for the selected scope.");
        foreach (var h in holders)
            db.ShipReleaseRequests.Add(new ShipReleaseRequest
            {
                ShipId = ship.Id, Scope = h.Scope, RequestingCompanyId = org!.Id, RequestedByUserId = me!.Id, HolderCompanyId = h.CompanyId,
                NotifyOnRelease = req.Notify,
            });
        await db.SaveChangesAsync();
        foreach (var g in holders.GroupBy(h => h.CompanyId))
        {
            var text = $"Ship {ship.Name} (IMO {ship.Imo}) has been reported in wrong company for {ScopesText(g.Select(x => x.Scope))}";
            var textTr = $"{ship.Name} (IMO {ship.Imo}) gemisi {ScopesTextTr(g.Select(x => x.Scope))} kapsamında yanlış şirkette kayıtlı olarak bildirildi";
            var body = new MrvTr.Infrastructure.Email.EmailSender.L(
                $"<p>{System.Net.WebUtility.HtmlEncode(text)} by company {System.Net.WebUtility.HtmlEncode(org!.Name)}. "
                + "If your company is no longer responsible for this ship, please remove it from your fleet in MRV-TR.</p>",
                $"<p>{System.Net.WebUtility.HtmlEncode(ship.Name)} (IMO {ship.Imo}) gemisi {ScopesTextTr(g.Select(x => x.Scope))} kapsamında "
                + $"{System.Net.WebUtility.HtmlEncode(org!.Name)} şirketi tarafından yanlış şirkette kayıtlı olarak bildirildi. "
                + "Şirketiniz artık bu gemiden sorumlu değilse gemiyi MRV-TR'deki filonuzdan çıkarınız.</p>") + MailFooter;
            foreach (var email in await db.Users.Where(u => u.OrganizationId == g.Key && u.Email != null).Select(u => u.Email!).ToListAsync())
                await mail.SendAsync(email, new("[MRV-TR] " + text, "[MRV-TR] " + textTr), body);
            await board.ToOrganizationAsync(g.Key, MessageLevel.Warning, $"{text} by company {org!.Name}.", "#private/myfleet");
        }
        return Ok(new { reported = holders.Select(h => h.Scope.ToString()) });
    }

    // --- Sorumluluğu bırak (dönemi kapat + o gemideki aktif atamaları da kapat) ---
    public async Task<Result<object>> ReleaseShip(Actor actor, string imo, ReleaseShipRequest? req = null)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;

        // THETIS: "Remove from MRV/ETS fleet" / "Remove from Fuel EU fleet" — yalnız o kapsamın dönemi kapanır (boşsa tümü)
        var periods = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .Where(rp => rp.Ship.Imo == imo && rp.CompanyId == org!.Id && (req == null || req.Scope == null || rp.Scope == req.Scope)
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today)).ToListAsync();
        if (periods.Count == 0) return Error.NotFound("You have no active responsibility for this ship.");

        foreach (var p in periods) p.EndDate = Today;
        var released = periods.Select(p => p.Scope).ToHashSet();

        // Atama sorumluluğa bağlıdır: kapsamın sorumluluğu biterken o kapsamdaki aktif atamalar da kapanır
        var shipId = periods[0].ShipId;
        var active = (await db.VerifierAssignments
            .Where(a => a.ShipId == shipId && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today))
            .ToListAsync()).Where(a => released.Contains(LegalScopes.Of(a.Regime)));
        foreach (var a in active) a.EndDate = Today;

        // THETIS: "Report ship in wrong company" talebinde "Notify me" seçenler gemi bırakılınca bilgilendirilir
        var requests = await db.ShipReleaseRequests.Where(r => r.ShipId == shipId && r.HolderCompanyId == org!.Id && r.ReleasedAt == null
            && released.Contains(r.Scope)).ToListAsync();
        foreach (var r in requests) r.ReleasedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        var ship = periods[0].Ship;
        foreach (var g in requests.Where(r => r.NotifyOnRelease).GroupBy(r => r.RequestedByUserId))
        {
            var email = await db.Users.Where(u => u.Id == g.Key).Select(u => u.Email).FirstOrDefaultAsync();
            if (string.IsNullOrEmpty(email)) continue;
            var text = $"Ship {ship.Name} (IMO {ship.Imo}) has been released from the current company for {ScopesText(g.Select(x => x.Scope))}";
            var textTr = $"{ship.Name} (IMO {ship.Imo}) gemisi {ScopesTextTr(g.Select(x => x.Scope))} kapsamında mevcut şirketten bırakıldı";
            await mail.SendAsync(email, new("[MRV-TR] " + text, "[MRV-TR] " + textTr),
                new MrvTr.Infrastructure.Email.EmailSender.L($"<p>{System.Net.WebUtility.HtmlEncode(text)}. You can now add the ship to your fleet.</p>",
                    $"<p>{System.Net.WebUtility.HtmlEncode(textTr)}. Gemiyi artık filonuza ekleyebilirsiniz.</p>") + MailFooter);
        }
        // H19: talep eden kullanıcıların panosu (e-posta isteyip istemediklerinden bağımsız)
        foreach (var g in requests.GroupBy(r => r.RequestedByUserId))
            await board.ToUsersAsync([g.Key], MessageLevel.Info, $"Ship {ship.Name} (IMO {ship.Imo}) has been released from the current company for "
                + $"{ScopesText(g.Select(x => x.Scope))}. You can now add the ship to your fleet.", "#private/myfleet");
        return Ok(new { message = "Responsibility released.", imo });
    }

    // --- Doğrulayıcı ata (yalnız o rejimde AKTİF 'Yetkili' kuruluş) ---
    public async Task<Result<object>> AssignVerifier(Actor actor, string imo, AssignVerifierRequest req)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;

        var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .FirstOrDefaultAsync(rp => rp.Ship.Imo == imo && rp.CompanyId == org!.Id && rp.Scope == LegalScopes.Of(req.Regime)
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (period is null) return Error.NotFound("You have no active responsibility for this ship in this scope.");

        var verifier = await db.Organizations
            .FirstOrDefaultAsync(o => o.Id == req.VerifierId && o.Type == OrganizationType.Dogrulayici);
        if (verifier is null) return Error.BadRequest("Verifier organisation not found.");

        // Rapor: yalnız o rejimde AKTİF 'Yetkili' durumu olan kuruluş atanabilir
        bool authorized = await db.VerifierAuthorizations.AnyAsync(va =>
            va.VerifierId == verifier.Id && va.Regime == req.Regime
            && (va.Status == VerifierAuthorizationStatus.Yetkili || va.Status == VerifierAuthorizationStatus.Basvuruldu)
            && va.StartDate <= Today && (va.EndDate == null || va.EndDate > Today));
        if (!authorized)
            return Error.Invalid("This organisation is not accredited for the selected regime.");

        // THETIS: listede yalnız şirketin ortaklık kurduğu (Established) doğrulayıcılar vardır
        bool partner = await db.VerifierPartnerships.AnyAsync(p => p.CompanyId == org!.Id && p.Status == PartnershipStatus.Established
            && (p.VerifierId == verifier.Id || p.VerifierId == verifier.ParentOrganizationId));
        if (!partner)
            return Error.Invalid("To assign a verifier to a ship, a partnership with the verifier has to be established.");

        bool exists = await db.VerifierAssignments.AnyAsync(a =>
            a.ShipId == period.ShipId && a.Regime == req.Regime
            && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today));
        if (exists)
            return Error.Conflict("An active assignment already exists for this ship and regime.");

        db.VerifierAssignments.Add(new VerifierAssignment
        {
            ShipId = period.ShipId, VerifierId = verifier.Id, Regime = req.Regime, StartDate = Today
        });
        await db.SaveChangesAsync();
        return CreatedAt("", new { message = "Verifier assigned." });
    }

    // --- THETIS gemi sayfası › Data history: sorumluluk dönemleri (kapsam, şirket, tarih) ve doğrulayıcı atamaları ---
    public async Task<Result<object>> ShipHistory(Actor actor, string imo)
    {
        var (shipId, _, error) = await GetShipForReadAsync(actor, imo, CancellationToken.None);
        if (error is not null) return error;
        var periods = await db.ResponsibilityPeriods.Where(rp => rp.ShipId == shipId)
            .Select(rp => new { rp.Scope, company = rp.CompanyName ?? rp.Company.Name, rp.Nature, rp.StartDate, rp.EndDate }).ToListAsync();
        var assignments = await db.VerifierAssignments.Where(a => a.ShipId == shipId)
            .Select(a => new { a.Regime, verifier = a.Verifier.Name, a.StartDate, a.EndDate }).ToListAsync();
        var events = periods.SelectMany(p => new[]
            {
                new { date = p.StartDate, @event = $"Ship added to {ScopeText(p.Scope)} fleet", entity = p.company, detail = p.Nature ?? "" },
            }.Concat(p.EndDate is { } e ? [new { date = e, @event = $"Ship removed from {ScopeText(p.Scope)} fleet", entity = p.company, detail = "" }] : []))
            .Concat(assignments.SelectMany(a => new[]
            {
                new { date = a.StartDate, @event = $"{(a.Regime == Regime.FuelEu ? "Fuel EU" : "MRV/ETS")} verifier assigned", entity = a.verifier, detail = "" },
            }.Concat(a.EndDate is { } e ? [new { date = e, @event = $"{(a.Regime == Regime.FuelEu ? "Fuel EU" : "MRV/ETS")} verifier unassigned", entity = a.verifier, detail = "" }] : [])))
            .OrderByDescending(x => x.date).ToList();
        return Ok(new { events });
    }

    // --- Atamayı bitir (gemi × rejim) ---
    public async Task<Result<object>> UnassignVerifier(Actor actor, string imo, RegimeRequest req)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;

        // Güvenlik: gemi benim aktif sorumluluğumda olmalı
        bool mine = await db.ResponsibilityPeriods.AnyAsync(rp => rp.Ship.Imo == imo && rp.CompanyId == org!.Id && rp.Scope == LegalScopes.Of(req.Regime)
            && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (!mine) return Error.NotFound("You have no active responsibility for this ship in this scope.");

        var assignment = await db.VerifierAssignments.Include(a => a.Ship)
            .FirstOrDefaultAsync(a => a.Ship.Imo == imo && a.Regime == req.Regime
                && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today));
        if (assignment is null) return Error.NotFound("No active assignment found.");

        assignment.EndDate = Today;
        await db.SaveChangesAsync();
        return Ok(new { message = "Atama bitirildi." });
    }

    // ===================== M3: Ortak faaliyet kaydı (Sefer) + rejim hesabı =====================
    /// <param name="Mass">Ton; boş (null) = henüz bilinmiyor (sefer hesaplanmaz), 0 = ölçülmüş sıfır.</param>
    public record FuelEntryRequest(string FuelKey, decimal? Mass, string? Machine, string? Category, bool RedII, string? PortActivity = null);
    public record VoyageRequest(
        string? DeparturePort, string? ArrivalPort, DateOnly DepartureDate, DateOnly ArrivalDate,
        decimal? DistanceNm, decimal? SeaHours, List<FuelEntryRequest> Fuels, int EtsYear, bool IceClass,
        string? DepartureTime = null, string? ArrivalTime = null, string? PortActivity = null, string? PortCountry = null, bool PortStay = false,
        int? DataVersion = null, string? Reason = null, string? VoyageNo = null);

    private static string? OptionalText(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // ---- Veri girişi denetimleri (birleşik test raporu B2, B5, B8, B9, B10, B13): sessizce dönüştürmek yerine reddet ----
    private static readonly string[] CsvDateFormats = ["yyyy-MM-dd", "dd-MM-yyyy", "dd/MM/yyyy", "dd.MM.yyyy"];
    private const decimal MaxFuelMass = 10_000_000m;

    /// <summary>CSV'de "henüz bilinmiyor" yazımları (boş hücre değil: boş hücre yazım hatası sayılır).</summary>
    internal static bool UnknownAmount(string text) =>
        text.Trim().ToLowerInvariant() is "unknown" or "bilinmiyor" or "?" or "n/a";

    /// <summary>Tarih: yalnız açık biçimler (yyyy-MM-dd · dd-MM-yyyy · dd/MM/yyyy · dd.MM.yyyy); boş/geçersiz = hata (B8).</summary>
    internal static bool TryCsvDate(string text, out DateOnly date) =>
        DateOnly.TryParseExact(text.Trim(), CsvDateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    /// <summary>
    /// Sayı: tek ondalık ayırıcı (nokta ya da virgül) kabul edilir; binlik ayırıcı ve belirsiz yazım reddedilir (B9).
    /// "1,5" = 1.5 · "1.5" = 1.5 · "1250" = 1250 · "1.250" / "1,250" belirsiz (1250 mi 1.25 mi) → hata.
    /// </summary>
    internal static bool TryCsvNumber(string text, out decimal value, out string? error)
    {
        value = 0; error = null;
        var s = text.Trim().Replace(" ", "");
        if (s.Length == 0) { error = "value is empty"; return false; }
        var seps = s.Count(ch => ch is '.' or ',');
        if (seps > 1) { error = $"'{text}' contains a thousands separator; write it without one (e.g. 1250 or 1250.5)"; return false; }
        if (seps == 1)
        {
            var at = s.IndexOfAny(['.', ',']);
            var intPart = s[..at].TrimStart('-', '+');
            if (s.Length - at - 1 == 3 && intPart.Length is >= 1 and <= 3)
            { error = $"'{text}' is ambiguous (thousands or decimal separator?); write e.g. 1250 or 1.25"; return false; }
            s = s.Replace(',', '.');
        }
        if (!decimal.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value))
        { error = $"'{text}' is not a valid number"; return false; }
        return true;
    }

    /// <summary>Kategori: hesap çarpanı tanımlı olanlardan biri olmalı (B10). ASCII yazımlar (EU-EU, EU->non-EU) kabul edilir.</summary>
    internal static string? CanonicalCategory(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = text.Trim().Replace("->", "→").Replace("—", "–");
        if (t.Equals("EU-EU", StringComparison.OrdinalIgnoreCase)) t = "EU–EU";
        return EmissionCalculator.CategoryFactor.Keys.FirstOrDefault(k => k.Equals(t, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Makine: metan kayması tanımlı olanlardan biri olmalı (B10); boş = "Not applicable".</summary>
    internal static string? CanonicalMachine(string? text) => string.IsNullOrWhiteSpace(text) ? "Not applicable"
        : EmissionCalculator.MachineSlip.Keys.FirstOrDefault(k => k.Equals(text.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Tarih sırası (B13): seferde varış kalkıştan önce olamaz; limanda (ATA→ATD) ayrılış varıştan önce olamaz.</summary>
    internal static string? DateOrderError(bool isPort, DateOnly departure, string? depTime, DateOnly arrival, string? arrTime)
    {
        var dep = departure.ToDateTime(TimeOnly.TryParse(depTime ?? "", CultureInfo.InvariantCulture, out var dt) ? dt : TimeOnly.MinValue);
        var arr = arrival.ToDateTime(TimeOnly.TryParse(arrTime ?? "", CultureInfo.InvariantCulture, out var at) ? at : TimeOnly.MinValue);
        if (!isPort && arr < dep) return "Arrival (ATA) cannot be before departure (ATD).";
        if (isPort && dep < arr) return "Departure from port (ATD) cannot be before arrival at port (ATA).";
        return null;
    }

    private static string? PortMetadataError(bool isPort, string? activity, string? country)
    {
        if (!isPort && (activity is not null || country is not null))
            return "Port activity and country can only be entered for port emissions.";
        if (activity is not (null or "At berth" or "Movement" or "At anchorage"))
            return "Port activity must be 'At berth', 'Movement' or 'At anchorage'.";
        if (country is not null && (country.Length != 2 || country.Any(c => c is < 'A' or > 'Z')))
            return "Port country must be a two-letter country code.";
        return null;
    }

    /// <summary>
    /// Seferin limanları sözlükten (UN/LOCODE) ve denizdeki yakıtın kapsam kategorisi: seferde iki limanın AEA üyeliğinden AB içi /
    /// AB'den çıkış / AB'ye giriş / kapsam dışı (kategori istemciden alınmaz). Liman kalışında tek liman; liman emisyonu yalnız AEA
    /// limanlarında raporlanır (AB 2015/757 Md. 9).
    /// </summary>
    private async Task<Result<(Port Departure, Port Arrival, string Category)>> ResolvePlacesAsync(bool isPort, string? departure, string? arrival,
        CancellationToken token, string? portCountry = null)
    {
        if (isPort)
        {
            var port = await ports.ResolveAsync(OptionalText(arrival) ?? departure, "port", token, portCountry);
            if (!port.IsSuccess) return port.Error!;
            if (!port.Value.IsEea)
                return Error.Invalid($"Port emissions are reported only for ports in the EEA; {port.Value.Name} ({port.Value.Locode}) is outside the EEA.");
            return (port.Value, port.Value, InPortCategory);
        }
        var dep = await ports.ResolveAsync(departure, "departure port", token);
        if (!dep.IsSuccess) return dep.Error!;
        var arr = await ports.ResolveAsync(arrival, "arrival port", token);
        if (!arr.IsSuccess) return arr.Error!;
        return (dep.Value, arr.Value, PortScope.Category(dep.Value.IsEea, arr.Value.IsEea));
    }

    /// <summary>
    /// Bir yakıt satırının kategorisi: liman kalışında "Within port"; seferde rıhtımda yakılan ("Within port" bildirilen) satır varış
    /// limanına aittir — liman AEA'daysa "Within port", değilse kapsam dışı; denizdeki satır seferin kategorisi.
    /// </summary>
    private static string LineCategory(bool isPort, string? declared, Port arrival, string seaCategory) =>
        isPort ? InPortCategory
        : declared == InPortCategory ? (arrival.IsEea ? InPortCategory : PortScope.OutOfScope)
        : seaCategory;

    /// <summary>Sefer formunun doğrulanmış girdisi: limanlar sözlükten, kategori sunucuda, seferin tarihinde yürürlükteki kural sürümleri.</summary>
    private sealed record VoyageInput(Port Departure, Port Arrival, string? PortCountry, List<FuelEntry> Fuels, Dictionary<Regime, RegimeProfile> Profiles);

    /// <summary>B2: dönem verilmezse bugünün yılı değil, kaydın kendi yılı (sefer: varış · liman: varış ATA).</summary>
    private static int EtsYearOf(VoyageRequest req) => req.EtsYear == 0 ? req.ArrivalDate.Year : req.EtsYear;

    private Task<ResponsibilityPeriod?> ActiveResponsibilityAsync(string imo, Guid companyId) =>
        db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .FirstOrDefaultAsync(rp => rp.Ship.Imo == imo && rp.CompanyId == companyId
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));

    /// <summary>Sefer kaydı ve düzeltmesinin ortak denetimleri (liman, tarih sırası, kural sürümü, yakıt satırları).</summary>
    private async Task<Result<VoyageInput>> ValidateVoyageAsync(VoyageRequest req, bool isPort)
    {
        var portActivity = OptionalText(req.PortActivity);
        if (PortMetadataError(isPort, portActivity, null) is { } metadataError)
            return Error.Invalid(metadataError);
        // limanlar sözlükten (UN/LOCODE); kategori limanların AEA üyeliğinden SUNUCUDA hesaplanır, istemcinin kategorisine bakılmaz
        var places = await ResolvePlacesAsync(isPort, req.DeparturePort, req.ArrivalPort, CancellationToken.None, req.PortCountry);
        if (!places.IsSuccess) return places.Error!;
        var (departure, arrival, category) = places.Value;

        if (DateOrderError(isPort, req.DepartureDate, req.DepartureTime, req.ArrivalDate, req.ArrivalTime) is { } orderError)
            return Error.Invalid(orderError);

        // seferin tarihinde (varış) yürürlükte onaylı kural sürümleri; yoksa hesap yapılmaz, sefer kaydedilmez
        var profiles = await ProfilesAtAsync(req.ArrivalDate, CancellationToken.None);
        if (!profiles.IsSuccess) return profiles.Error!;

        var fuels = new List<FuelEntry>(req.Fuels.Count);
        foreach (var f in req.Fuels)
        {
            if (!profiles.Value[Regime.Mrv].Rules().Fuels.ContainsKey(f.FuelKey))
                return Error.Invalid($"Unknown fuel type: {f.FuelKey}");
            // boş = henüz bilinmiyor; 0 = ölçülmüş sıfır
            if (f.Mass is < 0)
                return Error.Invalid("Fuel amount cannot be negative. Enter 0 if nothing was consumed, or leave it empty if it is not known yet.");
            if (f.Mass is > MaxFuelMass)
                return Error.Invalid("Fuel amount is too large.");
            if (CanonicalMachine(f.Machine) is not { } fuelMachine)
                return Error.Invalid($"Unknown machine type: {f.Machine}");
            var activity = OptionalText(f.PortActivity) ?? portActivity;
            if (PortMetadataError(isPort, activity, null) is { } activityError)
                return Error.Invalid(activityError);
            fuels.Add(new FuelEntry
            {
                FuelKey = f.FuelKey, Mass = f.Mass,
                Machine = fuelMachine,
                Category = LineCategory(isPort, CanonicalCategory(f.Category), arrival, category),
                RedII = f.RedII, PortActivity = activity, LineNo = fuels.Count + 1,
            });
        }
        return new VoyageInput(departure, arrival, isPort ? arrival.CountryCode : null, fuels, profiles.Value);
    }

    /// <summary>Doğrulanmış girdiyi sefere yazar (yakıt satırları hariç).</summary>
    private static void Apply(Voyage voyage, VoyageRequest req, VoyageInput input)
    {
        var commonActivity = input.Fuels[0].PortActivity;
        voyage.DeparturePort = input.Departure.Locode;
        voyage.ArrivalPort = input.Arrival.Locode;
        voyage.DepartureDate = req.DepartureDate;
        voyage.ArrivalDate = req.ArrivalDate;
        voyage.DepartureTime = req.DepartureTime;
        voyage.ArrivalTime = req.ArrivalTime;
        voyage.PortActivity = input.Fuels.All(f => f.PortActivity == commonActivity) ? commonActivity : null;
        voyage.PortCountry = input.PortCountry;
        voyage.DistanceNm = req.DistanceNm;
        voyage.SeaHours = req.SeaHours;
        // sefer numarası yalnız gönderilince değişir (eski istemcinin düzeltmesi numarayı silmez)
        if (req.VoyageNo is not null) voyage.VoyageNo = OptionalText(req.VoyageNo) is { Length: <= 30 } no ? no : null;
    }

    private static object VoyageSaved(Voyage voyage, List<CalculationRecord> records) => new
    {
        voyage.Id,
        voyage.DataVersion,
        // bilinmeyen yakıt miktarı varsa sefer kaydedilir ama hesaplanmaz
        complete = voyage.IsComplete(),
        snapshotHash = records.Count > 0 ? records[0].InputSnapshot.Hash : null,
        records = records.Select(c => new { regime = c.Regime.ToString(), c.Total, c.Period, c.ScopeNote }),
    };

    /// <summary>Gemiye sefer kaydeder (ORTAK faaliyet kaydı, bir kez) → üç rejim sonucu (YG-028/029).</summary>
    public async Task<Result<object>> RecordVoyage(Actor actor, string imo, VoyageRequest req)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;

        var period = await ActiveResponsibilityAsync(imo, org!.Id);
        if (period is null) return Error.NotFound("You have no active responsibility for this ship.");

        if (req.Fuels is null || req.Fuels.Count == 0)
            return Error.BadRequest("At least one fuel line is required.");
        // liman kalışı: açıkça (PortStay) ya da eski istemcide bütün yakıt satırları "Within port"
        var isPort = req.PortStay || req.Fuels.All(f => f.Category == InPortCategory);
        var input = await ValidateVoyageAsync(req, isPort);
        if (!input.IsSuccess) return input.Error!;

        var voyage = new Voyage { ShipId = period.ShipId, CompanyId = org.Id, FuelEntries = input.Value.Fuels };
        Apply(voyage, req, input.Value);
        db.Voyages.Add(voyage);
        var records = voyage.IsComplete() ? BuildCalculationRecords(voyage, EtsYearOf(req), req.IceClass, input.Value.Profiles) : [];
        await db.SaveChangesAsync();

        return CreatedAt($"/api/fleet/ships/{imo}/voyages", VoyageSaved(voyage, records));
    }

    private static string ReportRegimeName(Regime regime) => regime == Regime.FuelEu ? "FuelEU" : regime.ToString().ToUpperInvariant();

    /// <summary>
    /// Seferi düzeltir (rapor Tablo 60 adım 3–4; YG-036, 042, 044). Seferin yeni veri sürümü oluşur: önceki değerler, düzelten kullanıcı ve
    /// gerekçe denetim izine yazılır. Yeni girdi anlık görüntüsüyle üç rejimde yeniden hesaplanır; önceki hesap kayıtları ve anlık
    /// görüntüleri silinmez, değişmez, "güncel değil" olur. Seferin dönemindeki bir rapor gönderilmişse (içeriği kilitli) düzeltilmez:
    /// düzeltme raporun yeni revizyonuyla yapılır. Taslak ya da düzeltme istenmiş rapor "sonradan değişti, yeniden hesaplayın" uyarısı verir.
    /// Sefer / liman kalışı türü değişmez.
    /// </summary>
    public async Task<Result<object>> UpdateVoyage(Actor actor, string imo, Guid id, VoyageRequest req)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;

        var period = await ActiveResponsibilityAsync(imo, org!.Id);
        if (period is null) return Error.NotFound("You have no active responsibility for this ship.");
        var voyage = await db.Voyages.Include(v => v.FuelEntries)
            .FirstOrDefaultAsync(v => v.Id == id && v.ShipId == period.ShipId && v.CompanyId == org.Id);
        if (voyage is null) return Error.NotFound("The voyage could not be found.");
        // formu açtıktan sonra başkası düzelttiyse üzerine yazılmaz
        if (req.DataVersion is { } seen && seen != voyage.DataVersion)
            return Error.Conflict("This voyage was changed by someone else while you were editing it. Please reload the page and try again.", ErrorCodes.StaleVersion);
        if (req.Fuels is null || req.Fuels.Count == 0)
            return Error.BadRequest("At least one fuel line is required.");
        var reason = OptionalText(req.Reason);
        if (reason is { Length: > 500 })
            return Error.Invalid("The reason for the change can be at most 500 characters.");

        var isPort = voyage.FuelEntries.Count > 0 && voyage.FuelEntries.All(f => f.Category == InPortCategory);
        var input = await ValidateVoyageAsync(req, isPort);
        if (!input.IsSuccess) return input.Error!;

        // eski ve yeni dönemin raporları: gönderilmiş (kilitli) rapor varsa sefer düzeltilmez
        var current = await db.CalculationRecords.Where(c => c.VoyageId == voyage.Id && c.IsCurrent).ToListAsync();
        var year = EtsYearOf(req);
        var periods = current.Select(c => c.Period)
            .Concat([voyage.DepartureDate.Year, voyage.ArrivalDate.Year, req.DepartureDate.Year, req.ArrivalDate.Year, year])
            .Distinct().ToArray();
        var reports = await db.EmissionReports.AsNoTracking()
            .Where(r => r.ShipId == voyage.ShipId && periods.Contains(r.Period)).ToListAsync();
        if (reports.Where(r => !r.IsEditable).OrderBy(r => r.Period).ThenBy(r => r.Regime).FirstOrDefault() is { } locked)
            return Error.Conflict($"This voyage is part of the {ReportRegimeName(locked.Regime)} emission report for {locked.Period}, which has been submitted; "
                + "its content is locked. The correction is made in a new revision of the report.", ErrorCodes.RecordLocked);

        await using var transaction = await db.Database.BeginTransactionAsync();
        // önce eski hesaplar güncel olmaktan çıkar (sefer × rejim için tek güncel kayıt), sonra yeni veri sürümü ve hesap
        var now = DateTime.UtcNow;
        foreach (var record in current) { record.IsCurrent = false; record.SupersededAt = now; }
        await db.SaveChangesAsync();

        // yakıt satırları yeni veri sürümüyle değişir (eski satırlar denetim izinde ve önceki girdi anlık görüntüsünde)
        db.FuelEntries.RemoveRange(voyage.FuelEntries);
        voyage.FuelEntries.Clear();
        foreach (var fuel in input.Value.Fuels) fuel.VoyageId = voyage.Id;
        db.FuelEntries.AddRange(input.Value.Fuels);
        // EF yeni satırları sefere kendisi bağlar; bağlamadıysa (izlenmeyen sefer) eklenir — hesap tam bu satırlarla yapılır
        foreach (var fuel in input.Value.Fuels.Where(f => !voyage.FuelEntries.Contains(f))) voyage.FuelEntries.Add(fuel);
        Apply(voyage, req, input.Value);
        voyage.DataVersion++;
        voyage.UpdatedAt = now;
        voyage.ChangeReason = reason;
        // miktarı bilinmeyen satır kaldıysa yeni hesap yapılmaz (önceki hesaplar güncel değil kalır; dönemin raporu gönderilemez)
        var records = voyage.IsComplete() ? BuildCalculationRecords(voyage, year, req.IceClass, input.Value.Profiles) : [];
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(VoyageSaved(voyage, records));
    }

    public record VoyageCsvRequest(string Csv, int EtsYear, bool IceClass, bool PortOnly = false);

    /// <summary>
    /// Sefer emisyonlarını TOPLU yükler (THETIS "Upload file of voyage emissions"). Noktalı virgülle (;)
    /// ayrılmış CSV; başlık satırı sütun adlarını verir (makine adları virgül içerebildiği için ; tercih edildi).
    /// Her satır = bir sefer (tek yakıt satırı). Her sefer için M3 anlık görüntü + 3 rejim hesabı üretilir.
    /// </summary>
    public async Task<Result<object>> UploadVoyages(Actor actor, string imo, VoyageCsvRequest req)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;

        var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .FirstOrDefaultAsync(rp => rp.Ship.Imo == imo && rp.CompanyId == org!.Id
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (period is null) return Error.NotFound("You have no active responsibility for this ship.");

        if (string.IsNullOrWhiteSpace(req.Csv)) return Error.BadRequest("The file is empty.");
        var lines = req.Csv.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length < 2) return Error.BadRequest("A header and at least one data line are required.");

        var header = lines[0].Split(';').Select(h => h.Trim().ToLowerInvariant()).ToList();
        int Col(string n) => header.IndexOf(n);
        int iDep = Col("departureport"), iArr = Col("arrivalport"), iDd = Col("departuredate"), iAd = Col("arrivaldate"),
            iDist = Col("distancenm"), iFuel = Col("fuelkey"), iMass = Col("mass"), iCat = Col("category"), iMach = Col("machine");
        int iDt = Col("departuretime"), iAt = Col("arrivaltime"), iActivity = Col("portactivity"), iPort = Col("port"), iCountry = Col("portcountry");
        if (iFuel < 0 || iMass < 0)
            return Error.Invalid("The header must contain at least the 'fuelKey;mass' columns.");

        static bool ValidTime(string? value) => value is null
            || TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

        int created = 0;
        var errors = new List<string>();
        // Ş5: aynı sefer satırı (limanlar, tarih-saatler, yakıt, kütle, kategori, makine) ikinci kez kaydedilmez
        static string RowKey(string dep, string arr, DateOnly dd, string? dt, DateOnly ad, string? at, string fuel, decimal? mass, string cat, string mach) =>
            string.Join('|', dep.Trim().ToUpperInvariant(), arr.Trim().ToUpperInvariant(), dd.ToString("yyyy-MM-dd"), dt ?? "", ad.ToString("yyyy-MM-dd"), at ?? "",
                fuel, mass?.ToString("0.######", CultureInfo.InvariantCulture) ?? "?", cat, mach);
        var known = (await db.Voyages.Where(v => v.ShipId == period.ShipId)
                .SelectMany(v => v.FuelEntries.Select(f => new { v.DeparturePort, v.ArrivalPort, v.DepartureDate, v.DepartureTime, v.ArrivalDate, v.ArrivalTime, f.FuelKey, f.Mass, f.Category, f.Machine }))
                .ToListAsync())
            .Select(x => RowKey(x.DeparturePort, x.ArrivalPort, x.DepartureDate, x.DepartureTime, x.ArrivalDate, x.ArrivalTime, x.FuelKey, x.Mass, x.Category, x.Machine))
            .ToHashSet();
        for (int r = 1; r < lines.Length; r++)
        {
            var c = lines[r].Split(';');
            string Get(int i) => i >= 0 && i < c.Length ? c[i].Trim() : "";
            var fuelKey = Get(iFuel);
            if (!EmissionCalculator.Factors.ContainsKey(fuelKey)) { errors.Add($"Line {r + 1}: unknown fuel '{fuelKey}'."); continue; }
            // kütle: sayı (0 = ölçülmüş sıfır) ya da "unknown" / "bilinmiyor" / "?" (henüz bilinmiyor; sefer hesaplanmaz). Boş hücre hata.
            decimal? mass = null;
            if (!UnknownAmount(Get(iMass)))
            {
                if (!TryCsvNumber(Get(iMass), out var massValue, out var massError)) { errors.Add($"Line {r + 1}: mass — {massError}; write unknown if it is not known yet."); continue; }
                if (massValue is < 0 or > MaxFuelMass) { errors.Add($"Line {r + 1}: mass cannot be negative (0 = nothing consumed; unknown = not known yet)."); continue; }
                mass = massValue;
            }
            if (!TryCsvDate(Get(iDd), out var depDate) || !TryCsvDate(Get(iAd), out var arrDate))
            {
                errors.Add($"Line {r + 1}: departure and arrival dates are mandatory; format yyyy-MM-dd, dd-MM-yyyy, dd/MM/yyyy or dd.MM.yyyy.");
                continue;
            }
            decimal? dist = null;
            if (Get(iDist).Length > 0)
            {
                if (!TryCsvNumber(Get(iDist), out var dv, out var distError) || dv < 0) { errors.Add($"Line {r + 1}: distance — {distError ?? "cannot be negative"}."); continue; }
                dist = dv;
            }
            if (CanonicalMachine(Get(iMach)) is not { } machine) { errors.Add($"Line {r + 1}: unknown machine '{Get(iMach)}'."); continue; }
            // limanlar sözlükten; kategori limanlardan hesaplanır (dosyadaki kategori sütununa bakılmaz; "Within port" satırı liman kalışıdır)
            var isPortRow = req.PortOnly || CanonicalCategory(Get(iCat)) == InPortCategory;
            var places = await ResolvePlacesAsync(isPortRow, iPort >= 0 ? Get(iPort) : Get(iDep), iPort >= 0 ? Get(iPort) : Get(iArr), CancellationToken.None, Get(iCountry));
            if (!places.IsSuccess) { errors.Add($"Line {r + 1}: {places.Error!.Message}"); continue; }
            var (departure, arrival, category) = places.Value;
            var portCountry = isPortRow ? arrival.CountryCode : null;
            var portActivity = OptionalText(Get(iActivity));
            if (PortMetadataError(isPortRow, portActivity, null) is { } metadataError)
            {
                errors.Add($"Line {r + 1}: {metadataError}");
                continue;
            }
            var departureTime = OptionalText(Get(iDt));
            var arrivalTime = OptionalText(Get(iAt));
            if (!ValidTime(departureTime) || !ValidTime(arrivalTime))
            {
                errors.Add($"Line {r + 1}: departure and arrival times must be in HH:mm format.");
                continue;
            }
            if (DateOrderError(isPortRow, depDate, departureTime, arrDate, arrivalTime) is { } orderError)
            {
                errors.Add($"Line {r + 1}: {orderError}");
                continue;
            }

            if (!known.Add(RowKey(departure.Locode, arrival.Locode, depDate, departureTime, arrDate, arrivalTime, fuelKey, mass, category, machine)))
            {
                errors.Add($"Line {r + 1}: this voyage line is already recorded.");
                continue;
            }

            var voyage = new Voyage
            {
                ShipId = period.ShipId, CompanyId = org!.Id,
                DeparturePort = departure.Locode, ArrivalPort = arrival.Locode,
                DepartureDate = depDate, ArrivalDate = arrDate, DepartureTime = departureTime, ArrivalTime = arrivalTime,
                PortActivity = portActivity, PortCountry = portCountry, DistanceNm = dist,
                FuelEntries = new List<FuelEntry> { new()
                {
                    FuelKey = fuelKey, Mass = mass,
                    Machine = machine,
                    Category = category, PortActivity = portActivity,
                } },
            };
            // satırın tarihinde kural sürümü yoksa satır hesaplanmaz, kaydedilmez
            var rowProfiles = await ProfilesAtAsync(arrDate, CancellationToken.None);
            if (!rowProfiles.IsSuccess) { errors.Add($"Line {r + 1}: {rowProfiles.Error!.Message}"); continue; }
            db.Voyages.Add(voyage);
            // B2: dönem her satırın kendi tarihinden (bugünün yılı değil); arayüz yıl göndermez (EtsYear = 0)
            var rowYear = req.EtsYear == 0 ? arrDate.Year : req.EtsYear;
            if (mass is not null) BuildCalculationRecords(voyage, rowYear, req.IceClass, rowProfiles.Value); // anlık görüntü + 3 rejim kaydı
            created++;
        }
        await db.SaveChangesAsync();
        return Ok(new { created, failed = errors.Count, errors });
    }

    public record DeletePortEmissionsRequest(List<Guid> Ids);
    public async Task<Result<object>> DeletePortEmissions(Actor actor, string imo, DeletePortEmissionsRequest req)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;

        if (req.Ids is null || req.Ids.Count == 0 || req.Ids.Contains(Guid.Empty))
            return Error.BadRequest("Select the port emissions to delete.");

        var ids = req.Ids.Distinct().ToArray();
        var companyId = org!.Id;
        var today = Today;
        var activePeriods = db.ResponsibilityPeriods.Where(rp => rp.CompanyId == companyId
            && rp.StartDate <= today && (rp.EndDate == null || rp.EndDate > today));
        var selected = db.Voyages.Where(v => ids.Contains(v.Id) && v.CompanyId == companyId && v.Ship.Imo == imo
            && activePeriods.Any(rp => rp.ShipId == v.ShipId)
            && v.FuelEntries.Any() && !v.FuelEntries.Any(f => f.Category != InPortCategory));
        if (await selected.CountAsync() != ids.Length)
            return Error.NotFound("One or more of the selected port emissions could not be found.");

        // Rapor toplamı oluşturulduğunda sabitlenir. Kaynağı silmek raporun hesap iziyle tutarsızlık yaratır.
        var deletable = selected.Where(v => !db.CalculationRecords.Any(c => c.VoyageId == v.Id
            && db.EmissionReports.Any(r => r.ShipId == v.ShipId && r.Period == c.Period && r.Regime == c.Regime)));

        await using var transaction = await db.Database.BeginTransactionAsync();
        // Bağlı yakıt ve hesap satırları FK cascade ile aynı işlemde silinir. Girdi anlık görüntüleri korunur.
        var deleted = await deletable.ExecuteDeleteAsync();
        if (deleted != ids.Length)
            return Error.Conflict("At least one of the selected records is linked to a report or has changed. No records were deleted.", ErrorCodes.RecordLocked);

        await transaction.CommitAsync();
        return Ok(new { deleted });
    }

    public record DeleteVoyageEmissionsRequest(List<Guid> Ids);

    /// <summary>Sefer emisyonlarını siler (liman emisyonları hariç; rapora bağlı kayıtlar silinmez).</summary>
    public async Task<Result<object>> DeleteVoyageEmissions(Actor actor, string imo, DeleteVoyageEmissionsRequest req)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;

        if (req.Ids is null || req.Ids.Count == 0 || req.Ids.Contains(Guid.Empty))
            return Error.BadRequest("Select the voyage emissions to delete.");

        var ids = req.Ids.Distinct().ToArray();
        var companyId = org!.Id;
        var today = Today;
        var activePeriods = db.ResponsibilityPeriods.Where(rp => rp.CompanyId == companyId
            && rp.StartDate <= today && (rp.EndDate == null || rp.EndDate > today));
        var selected = db.Voyages.Where(v => ids.Contains(v.Id) && v.CompanyId == companyId && v.Ship.Imo == imo
            && activePeriods.Any(rp => rp.ShipId == v.ShipId)
            && (!v.FuelEntries.Any() || v.FuelEntries.Any(f => f.Category != InPortCategory)));
        if (await selected.CountAsync() != ids.Length)
            return Error.NotFound("One or more of the selected voyage emissions could not be found.");

        var deletable = selected.Where(v => !db.CalculationRecords.Any(c => c.VoyageId == v.Id
            && db.EmissionReports.Any(r => r.ShipId == v.ShipId && r.Period == c.Period && r.Regime == c.Regime)));

        await using var transaction = await db.Database.BeginTransactionAsync();
        var deleted = await deletable.ExecuteDeleteAsync();
        if (deleted != ids.Length)
            return Error.Conflict("At least one of the selected records is linked to a report or has changed. No records were deleted.", ErrorCodes.RecordLocked);

        await transaction.CommitAsync();
        return Ok(new { deleted });
    }

    /// <summary>
    /// Sefer için DEĞİŞMEZ girdi anlık görüntüsü (YG-042) + rejim başına kalıcı hesaplama kaydı
    /// (aktif rejim profili sürümüne bağlı; YG-041/045). Yeni kayıtlar context'e eklenir (SaveChanges çağıran yapar).
    /// </summary>
    /// <summary>
    /// Tarihte yürürlükte onaylı profil: geçerlilik aralığı tarihi kapsayan en yeni sürüm. Yoksa null — hesap yapılmaz, varsayılan
    /// değerlere düşülmez (rapor Ek A.5.3 "boşluk olmamalı").
    /// </summary>
    internal static RegimeProfile? RegimeProfileAt(IEnumerable<RegimeProfile> approved, Regime r, DateOnly at) =>
        approved.Where(p => p.Regime == r && p.ValidFrom <= at && (p.ValidTo == null || p.ValidTo > at))
            .OrderByDescending(p => p.ValidFrom).ThenByDescending(p => p.Version).FirstOrDefault();

    /// <summary>Bir tarih için kural sürümü yok: açıklamalı hata (kod: rule_version_missing).</summary>
    internal static Error RuleVersionMissing(Regime r, DateOnly at) =>
        Error.Invalid($"There is no approved rule version for {r.ToString().ToUpperInvariant()} on {at:dd.MM.yyyy}; no calculation was made.", ErrorCodes.RuleVersionMissing);

    /// <summary>Tarihte yürürlükte MRV, ETS ve DCS profilleri; biri yoksa hata.</summary>
    private async Task<Result<Dictionary<Regime, RegimeProfile>>> ProfilesAtAsync(DateOnly at, CancellationToken token)
    {
        var approved = await db.RegimeProfiles.Where(p => p.Approved).ToListAsync(token);
        var set = new Dictionary<Regime, RegimeProfile>();
        foreach (var regime in new[] { Regime.Mrv, Regime.Ets, Regime.Dcs })
        {
            if (RegimeProfileAt(approved, regime, at) is not { } profile) return RuleVersionMissing(regime, at);
            set[regime] = profile;
        }
        return set;
    }

    private List<CalculationRecord> BuildCalculationRecords(Voyage voyage, int year, bool ice, IReadOnlyDictionary<Regime, RegimeProfile> profiles)
    {
        var payload = JsonSerializer.Serialize(new
        {
            fuels = voyage.FuelEntries.Select(f => new { f.FuelKey, f.Mass, f.Machine, f.Category, f.RedII }),
            etsYear = year,
            iceClass = ice,
        });
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        var snapshot = new InputSnapshot { Payload = payload, Hash = hash };
        db.InputSnapshots.Add(snapshot);

        // Seferin tarihinde (varış) yürürlükte, onaylı rejim profili — BUGÜNÜN değil. Hesap o profilin değerleriyle (faktörler, kapsam
        // oranları, geçiş oranı, GWP) yapılır: kayıttaki profil ile sonuç her zaman tutarlıdır.
        var scopeNote = string.Join(" + ", voyage.FuelEntries.Select(f => f.Category).Distinct());

        var records = new List<CalculationRecord>();
        foreach (var rr in VoyageEmissions.Compute(voyage, year, ice, (Func<string, EmissionRules>)(r => profiles[Enum.Parse<Regime>(r)].Rules())))
        {
            var regime = Enum.Parse<Regime>(rr.Regime);
            var profile = profiles[regime];
            var record = new CalculationRecord
            {
                VoyageId = voyage.Id, Regime = regime,
                RegimeProfileId = profile.Id, RegimeProfile = profile,
                InputSnapshotId = snapshot.Id, InputSnapshot = snapshot,
                Period = year, Total = rr.Total, ScopeNote = scopeNote, VoyageDataVersion = voyage.DataVersion,
            };
            db.CalculationRecords.Add(record);
            records.Add(record);
        }
        return records;
    }

    /// <summary>Geminin seferleri + her sefer için KALICI hesaplama kayıtları (profil sürümü + girdi özeti).</summary>
    public async Task<Result<VoyageList>> ShipVoyages(Actor actor, string imo)
    {
        // şirket kendi gemisi · doğrulayıcı atandığı gemide salt okunur (sorumlu şirketin seferleri)
        var (_, org, error) = await GetShipForReadAsync(actor, imo, CancellationToken.None);
        if (error is not null) return error;

        var voyages = await db.Voyages.Include(v => v.FuelEntries)
            .Where(v => v.Ship.Imo == imo && v.CompanyId == org!.Id)
            .OrderByDescending(v => v.DepartureDate).ToListAsync();
        var ids = voyages.Select(v => v.Id).ToList();
        // yalnız güncel hesaplar (düzeltilen seferin önceki hesapları kayıtlı ama güncel değil)
        var records = await db.CalculationRecords.Include(c => c.RegimeProfile).Include(c => c.InputSnapshot)
            .Where(c => ids.Contains(c.VoyageId) && c.IsCurrent).ToListAsync();
        // listelerde "Rotterdam (NLRTM)": kodu sözlükte olan limanların adı
        var portNames = await ports.NamesAsync(voyages.SelectMany(v => new[] { v.DeparturePort, v.ArrivalPort }), CancellationToken.None);

        var result = voyages.Select(v => new VoyageView(
            v.Id, v.DeparturePort, v.ArrivalPort, v.DepartureDate, v.ArrivalDate,
            v.DepartureTime, v.ArrivalTime, v.PortActivity, v.PortCountry, v.DistanceNm, v.SeaHours,
            // FuelEU "Through Ice": seferin son hesap girdisindeki buz işareti
            records.Where(c => c.VoyageId == v.Id).OrderByDescending(c => c.ComputedAt)
                .Select(c => c.InputSnapshot.Payload).FirstOrDefault() is { } payload
                && JsonSerializer.Deserialize<AnnualSourceInput>(payload, AnnualJson)?.IceClass == true,
            [.. v.FuelEntries.OrderBy(f => f.LineNo).Select(f => new VoyageFuelView(f.FuelKey, f.Mass, f.Category, f.Machine, f.PortActivity ?? v.PortActivity, f.RedII))],
            [.. records.Where(c => c.VoyageId == v.Id).Select(c => new VoyageRecordView(
                c.Regime, c.Total, c.Period, c.ScopeNote, c.RegimeProfile.RuleVersion, c.RegimeProfile.MethodVersion,
                c.RegimeProfile.FactorSource, c.InputSnapshot.Hash, c.ComputedAt))],
            portNames.GetValueOrDefault(v.DeparturePort), portNames.GetValueOrDefault(v.ArrivalPort), v.DataVersion, v.UpdatedAt, v.IsComplete(),
            v.VoyageNo)).ToList();
        return new VoyageList(voyages.Count, result);
    }
}
