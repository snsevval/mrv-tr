using MrvTr.Application.Messaging;
using MrvTr.Infrastructure.Email;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Domain.Activity;
using MrvTr.Domain.Emissions;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Controllers;

/// <summary>
/// Filo yönetimi — yalnız ŞİRKET çalışma alanı, yalnız KENDİ gemileri (rapor Tablo 41, YG-011…020).
/// Erişim ilişkisi zamanlıdır: bir dönemi/atamayı açıp kapatmak, ilgili kurumun gördüğü veriyi
/// ANINDA değiştirir (M2 kabul: "atama/dönem değişince erişim değişir").
///  • Sorumluluk dönemi (gemi × şirket × tarih) — kayıt/bırakma/şirket değişimi
///  • Doğrulayıcı ataması (gemi × doğrulayıcı × rejim) — yalnız o rejimde AKTİF 'Yetkili' kuruluş atanabilir
/// Yazma işlemleri Salt Okuyucu'ya kapalıdır (rapor Tablo 40).
/// </summary>
[Authorize]
[ApiController]
[Route("api/fleet")]
public partial class FleetController : ControllerBase
{
    private readonly MrvTrDbContext db;
    private readonly UserManager<ApplicationUser> userManager;
    private readonly MrvTr.Infrastructure.Email.EmailSender mail;
    private readonly MrvTr.Application.Messaging.MessageBoard board;

    public FleetController(MrvTrDbContext db, UserManager<ApplicationUser> userManager, MrvTr.Infrastructure.Email.EmailSender mail, MrvTr.Application.Messaging.MessageBoard board)
    {
        this.db = db;
        this.userManager = userManager;
        this.mail = mail;
        this.board = board;
    }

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
    [HttpPut("ships/{imo}/nature")]
    public async Task<IActionResult> SetShipNature(string imo, ShipNatureRequest req)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;
        var rp = await db.ResponsibilityPeriods.FirstOrDefaultAsync(x => x.Ship.Imo == imo && x.CompanyId == org!.Id && x.Scope == req.Scope
            && x.StartDate <= Today && (x.EndDate == null || x.EndDate > Today));
        if (rp is null) return NotFound(new { message = "The ship is not in your fleet for this legal scope." });
        var nature = (req.Nature ?? "").Trim();
        rp.Nature = nature == "" ? null : nature.Length > 100 ? nature[..100] : nature;
        if (!string.IsNullOrWhiteSpace(req.CompanyName)) rp.CompanyName = req.CompanyName.Trim().Length > 200 ? req.CompanyName.Trim()[..200] : req.CompanyName.Trim();
        await db.SaveChangesAsync();
        return Ok(new { nature = rp.Nature, company = rp.CompanyName });
    }
    public record ShipsNotFoundRequest(List<string>? Imos);

    // --- THETIS Add ship preview › "Report ships not found": sistem yöneticisine bildirilir ---
    [HttpPost("ships/not-found")]
    public async Task<IActionResult> ReportShipsNotFound(ShipsNotFoundRequest req)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;
        var imos = (req.Imos ?? []).Select(x => (x ?? "").Trim()).Where(x => x.Length is >= 7 and <= 10 && x.All(char.IsDigit)).Distinct().Take(500).ToList();
        if (imos.Count == 0) return BadRequest(new { message = "No ships to report." });
        var me = await userManager.GetUserAsync(User);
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
    [HttpPut("ships/{imo}/particulars")]
    public async Task<IActionResult> UpdateParticulars(string imo, ShipParticularsRequest req)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;
        var ship = await db.Ships.FirstOrDefaultAsync(s => s.Imo == imo);
        if (ship is null) return NotFound();
        bool holder = await db.ResponsibilityPeriods.AnyAsync(rp => rp.ShipId == ship.Id && rp.CompanyId == org!.Id
            && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (!holder) return Forbid();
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
        if (missing.Count > 0) return BadRequest(new { message = "Please fill in the mandatory fields: " + string.Join(", ", missing) });
        var json = req.Particulars?.GetRawText() ?? "{}";
        if (json.Length > 20000) return BadRequest(new { message = "Ship particulars are too long." });
        if (T(req.Name).Length > 200 || T(req.ShipType).Length > 100 || T(req.Flag).Length > 100)
            return BadRequest(new { message = "One or more fields are too long." });
        ship.Name = T(req.Name); ship.ShipType = T(req.ShipType); ship.Flag = T(req.Flag); ship.ParticularsJson = json;
        await db.SaveChangesAsync();
        return Ok(new { ship.Imo, ship.Name, ship.ShipType, ship.Flag, particulars = ship.ParticularsJson });
    }
    public record AssignVerifierRequest(Guid VerifierId, Regime Regime);
    public record RegimeRequest(Regime Regime);

    /// <summary>Geçerli kullanıcının ŞİRKET kurumunu çöz; değilse uygun hata.</summary>
    private async Task<(Organization? org, IActionResult? error)> GetCompanyAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return (null, Unauthorized());
        if (user.Role == OrgRole.SaltOkuyucu) return (null, Forbid()); // salt okuyucu yazamaz (Tablo 40)
        var org = await db.Organizations.FindAsync(user.OrganizationId);
        if (org is null || org.Type != OrganizationType.Sirket) return (null, Forbid());
        return (org, null);
    }

    // --- Kendi filom: aktif gemiler + aktif doğrulayıcı atamaları ---
    [HttpGet("ships")]
    public async Task<IActionResult> MyFleet()
    {
        var (org, error) = await GetCompanyAsync();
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
        var details = await Services.CompanyDetails.LoadAsync(db, holders.Select(h => (h.CompanyId, h.company)));

        var assignments = await db.VerifierAssignments
            .Where(a => shipIds.Contains(a.ShipId) && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today))
            .Select(a => new { a.Id, a.ShipId, a.VerifierId, VerifierName = a.Verifier.Name, a.Regime, a.StartDate })
            .ToListAsync();

        var result = ships.Select(s =>
        {
            var myScopes = mine.Where(m => m.ShipId == s.Id).Select(m => m.Scope).Distinct().ToList();
            return new
            {
                s.Id, s.Imo, s.Name, s.ShipType, s.Flag, particulars = s.ParticularsJson,
                scopes = myScopes.Select(x => x.ToString()),
                scopeCompanies = holders.Where(h => h.ShipId == s.Id).Select(h => new
                {
                    scope = h.Scope.ToString(), h.company, mine = h.CompanyId == org!.Id, effectiveDate = h.StartDate, nature = h.Nature,
                    details = details.GetValueOrDefault((h.CompanyId, h.company)),
                }),
                // doğrulayıcılar yalnız şirketin üstlendiği kapsamlarda görünür
                assignments = assignments
                    .Where(a => a.ShipId == s.Id && myScopes.Contains(LegalScopes.Of(a.Regime)))
                    .Select(a => new { a.Id, a.VerifierId, a.VerifierName, regime = a.Regime, startDate = a.StartDate }),
            };
        });

        // THETIS: filodan çıkarılan gemiler "In Fleet = No" ile görüntülenmeye devam eder (işlenmiş veriler)
        var formerIds = await db.ResponsibilityPeriods
            .Where(rp => rp.CompanyId == org!.Id && rp.EndDate != null && rp.EndDate <= Today && !shipIds.Contains(rp.ShipId))
            .Select(rp => rp.ShipId).Distinct().ToListAsync();
        var formerShips = await db.Ships.Where(s => formerIds.Contains(s.Id)).OrderBy(s => s.Imo)
            .Select(s => new { s.Id, s.Imo, s.Name, s.ShipType, s.Flag, particulars = s.ParticularsJson }).ToListAsync();

        return Ok(new { count = ships.Count, ships = result, formerShips });
    }

    // --- Atanabilir doğrulayıcılar: o an AKTİF 'Yetkili' kuruluşlar (+ hangi rejimlerde) ---
    [HttpGet("verifiers")]
    public async Task<IActionResult> AuthorizedVerifiers()
    {
        var (_, error) = await GetCompanyAsync();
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
    [HttpPost("ships")]
    public async Task<IActionResult> RegisterShip(RegisterShipRequest req)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;

        var imo = (req.Imo ?? "").Trim();
        if (imo.Length is < 7 or > 10 || !imo.All(char.IsDigit))
            return BadRequest(new { message = "Invalid IMO number (7–10 digits)." });
        if (string.IsNullOrWhiteSpace(req.Name))
            return BadRequest(new { message = "Ship name is required." });

        // H15: gemi tipi serbest metin değil, THETIS listesinden
        if (!string.IsNullOrWhiteSpace(req.ShipType) && !ShipTypes.Contains(req.ShipType.Trim()))
            return UnprocessableEntity(new { message = $"Unknown ship type '{req.ShipType}'. Choose one of: {string.Join(", ", ShipTypes)}." });
        var scopes = (req.Scopes is { Count: > 0 } ? req.Scopes : LegalScopes.All.ToList()).Distinct().ToList();
        var ship = await db.Ships.FirstOrDefaultAsync(s => s.Imo == imo);
        if (ship is not null)
        {
            // Her kapsamda aynı anda tek sorumlu şirket: o kapsamda aktif dönem varsa reddet (önce bırakılmalı)
            bool activeElsewhere = await db.ResponsibilityPeriods.AnyAsync(rp =>
                rp.ShipId == ship.Id && scopes.Contains(rp.Scope) && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
            if (activeElsewhere)
                return Conflict(new { message = "This ship is currently in another active responsibility period for the selected scope." });
        }
        else
        {
            ship = new Ship { Imo = imo, Name = req.Name.Trim(), ShipType = req.ShipType?.Trim(), Flag = req.Flag?.Trim() };
            db.Ships.Add(ship);
        }

        // Ship and Company effect date (THETIS): geçmiş bir tarih olabilir; gelecekte olamaz (dönem aktif olmalı)
        var start = req.EffectiveDate ?? Today;
        if (start > Today) return BadRequest(new { message = "Effect date cannot be in the future." });
        // B22: devir tarihi önceki şirketin sorumluluk dönemiyle çakışamaz (aynı gün iki sorumlu şirket olmaz)
        var overlapEnd = await db.ResponsibilityPeriods.Where(rp => rp.ShipId == ship.Id && scopes.Contains(rp.Scope)
                && rp.EndDate != null && rp.EndDate > start)
            .MaxAsync(rp => rp.EndDate);
        if (overlapEnd is { } prevEnd)
            return Conflict(new { message = $"Ship and Company effect date overlaps the previous company's responsibility period, which ended on {prevEnd:dd-MM-yyyy}. Please choose a date on or after {prevEnd:dd-MM-yyyy}." });
        var nature = string.IsNullOrWhiteSpace(req.Nature) ? null : req.Nature.Trim();
        if (nature is { Length: > 100 }) return BadRequest(new { message = "Nature of the Company is too long." });
        var companyName = string.IsNullOrWhiteSpace(req.CompanyName) ? null : req.CompanyName.Trim();
        if (companyName is { Length: > 200 }) return BadRequest(new { message = "Company name is too long." });
        foreach (var scope in scopes)
            db.ResponsibilityPeriods.Add(new ResponsibilityPeriod { Ship = ship, CompanyId = org!.Id, StartDate = start, Scope = scope, Nature = nature, CompanyName = companyName });
        await db.SaveChangesAsync();
        return Created($"/api/fleet/ships/{ship.Imo}", new { ship.Id, ship.Imo, ship.Name });
    }

    // --- Add ship: IMO ile ara (THETIS) → gemi bilgisi + önceki şirketin doğrulanmış kısmi raporu var mı ---
    [HttpGet("ships/lookup/{imo}")]
    public async Task<IActionResult> LookupShip(string imo)
    {
        var (org, error) = await GetCompanyAsync();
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
    [HttpPost("ships/{imo}/wrong-company")]
    public async Task<IActionResult> ReportWrongCompany(string imo, WrongCompanyRequest req)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;
        var me = await userManager.GetUserAsync(User);
        var ship = await db.Ships.FirstOrDefaultAsync(s => s.Imo == imo);
        if (ship is null) return NotFound(new { message = "Ship not found." });
        var scopes = (req.Scopes is { Count: > 0 } ? req.Scopes : LegalScopes.All.ToList()).Distinct().ToList();
        var holders = await db.ResponsibilityPeriods.Where(rp => rp.ShipId == ship.Id && scopes.Contains(rp.Scope) && rp.CompanyId != org!.Id
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today))
            .Select(rp => new { rp.Scope, rp.CompanyId }).ToListAsync();
        if (holders.Count == 0) return Conflict(new { message = "The ship is not claimed by another company for the selected scope." });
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
    [HttpPost("ships/{imo}/release")]
    public async Task<IActionResult> ReleaseShip(string imo, [FromBody] ReleaseShipRequest? req = null)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;

        // THETIS: "Remove from MRV/ETS fleet" / "Remove from Fuel EU fleet" — yalnız o kapsamın dönemi kapanır (boşsa tümü)
        var periods = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .Where(rp => rp.Ship.Imo == imo && rp.CompanyId == org!.Id && (req == null || req.Scope == null || rp.Scope == req.Scope)
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today)).ToListAsync();
        if (periods.Count == 0) return NotFound(new { message = "You have no active responsibility for this ship." });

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
    [HttpPost("ships/{imo}/assign-verifier")]
    public async Task<IActionResult> AssignVerifier(string imo, AssignVerifierRequest req)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;

        var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .FirstOrDefaultAsync(rp => rp.Ship.Imo == imo && rp.CompanyId == org!.Id && rp.Scope == LegalScopes.Of(req.Regime)
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (period is null) return NotFound(new { message = "You have no active responsibility for this ship in this scope." });

        var verifier = await db.Organizations
            .FirstOrDefaultAsync(o => o.Id == req.VerifierId && o.Type == OrganizationType.Dogrulayici);
        if (verifier is null) return BadRequest(new { message = "Verifier organisation not found." });

        // Rapor: yalnız o rejimde AKTİF 'Yetkili' durumu olan kuruluş atanabilir
        bool authorized = await db.VerifierAuthorizations.AnyAsync(va =>
            va.VerifierId == verifier.Id && va.Regime == req.Regime
            && (va.Status == VerifierAuthorizationStatus.Yetkili || va.Status == VerifierAuthorizationStatus.Basvuruldu)
            && va.StartDate <= Today && (va.EndDate == null || va.EndDate > Today));
        if (!authorized)
            return UnprocessableEntity(new { message = "This organisation is not accredited for the selected regime." });

        // THETIS: listede yalnız şirketin ortaklık kurduğu (Established) doğrulayıcılar vardır
        bool partner = await db.VerifierPartnerships.AnyAsync(p => p.CompanyId == org!.Id && p.Status == PartnershipStatus.Established
            && (p.VerifierId == verifier.Id || p.VerifierId == verifier.ParentOrganizationId));
        if (!partner)
            return UnprocessableEntity(new { message = "To assign a verifier to a ship, a partnership with the verifier has to be established." });

        bool exists = await db.VerifierAssignments.AnyAsync(a =>
            a.ShipId == period.ShipId && a.Regime == req.Regime
            && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today));
        if (exists)
            return Conflict(new { message = "An active assignment already exists for this ship and regime." });

        db.VerifierAssignments.Add(new VerifierAssignment
        {
            ShipId = period.ShipId, VerifierId = verifier.Id, Regime = req.Regime, StartDate = Today
        });
        await db.SaveChangesAsync();
        return Created("", new { message = "Verifier assigned." });
    }

    // --- THETIS gemi sayfası › Data history: sorumluluk dönemleri (kapsam, şirket, tarih) ve doğrulayıcı atamaları ---
    [HttpGet("ships/{imo}/history")]
    public async Task<IActionResult> ShipHistory(string imo)
    {
        var (shipId, _, error) = await GetShipForReadAsync(imo, HttpContext.RequestAborted);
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
    [HttpPost("ships/{imo}/unassign-verifier")]
    public async Task<IActionResult> UnassignVerifier(string imo, RegimeRequest req)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;

        // Güvenlik: gemi benim aktif sorumluluğumda olmalı
        bool mine = await db.ResponsibilityPeriods.AnyAsync(rp => rp.Ship.Imo == imo && rp.CompanyId == org!.Id && rp.Scope == LegalScopes.Of(req.Regime)
            && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (!mine) return NotFound(new { message = "You have no active responsibility for this ship in this scope." });

        var assignment = await db.VerifierAssignments.Include(a => a.Ship)
            .FirstOrDefaultAsync(a => a.Ship.Imo == imo && a.Regime == req.Regime
                && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today));
        if (assignment is null) return NotFound(new { message = "No active assignment found." });

        assignment.EndDate = Today;
        await db.SaveChangesAsync();
        return Ok(new { message = "Atama bitirildi." });
    }

    // ===================== M3: Ortak faaliyet kaydı (Sefer) + rejim hesabı =====================
    public record FuelEntryRequest(string FuelKey, decimal Mass, string? Machine, string? Category, bool RedII, string? PortActivity = null);
    public record VoyageRequest(
        string? DeparturePort, string? ArrivalPort, DateOnly DepartureDate, DateOnly ArrivalDate,
        decimal? DistanceNm, decimal? SeaHours, List<FuelEntryRequest> Fuels, int EtsYear, bool IceClass,
        string? DepartureTime = null, string? ArrivalTime = null, string? PortActivity = null, string? PortCountry = null);

    private static string? OptionalText(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // ---- Veri girişi denetimleri (birleşik test raporu B2, B5, B8, B9, B10, B13): sessizce dönüştürmek yerine reddet ----
    private static readonly string[] CsvDateFormats = ["yyyy-MM-dd", "dd-MM-yyyy", "dd/MM/yyyy", "dd.MM.yyyy"];
    private const decimal MaxFuelMass = 10_000_000m;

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

    /// <summary>Gemiye sefer kaydeder (ORTAK faaliyet kaydı, bir kez) → üç rejim sonucu (YG-028/029).</summary>
    [HttpPost("ships/{imo}/voyages")]
    public async Task<IActionResult> RecordVoyage(string imo, VoyageRequest req)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;

        var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .FirstOrDefaultAsync(rp => rp.Ship.Imo == imo && rp.CompanyId == org!.Id
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (period is null) return NotFound(new { message = "You have no active responsibility for this ship." });

        if (req.Fuels is null || req.Fuels.Count == 0)
            return BadRequest(new { message = "At least one fuel line is required." });
        var isPort = req.Fuels.All(f => f.Category == InPortCategory);
        var portActivity = OptionalText(req.PortActivity);
        var portCountry = OptionalText(req.PortCountry)?.ToUpperInvariant();
        if (PortMetadataError(isPort, portActivity, portCountry) is { } metadataError)
            return UnprocessableEntity(new { message = metadataError });

        if (DateOrderError(isPort, req.DepartureDate, req.DepartureTime, req.ArrivalDate, req.ArrivalTime) is { } orderError)
            return UnprocessableEntity(new { message = orderError });

        var fuels = new List<FuelEntry>(req.Fuels.Count);
        foreach (var f in req.Fuels)
        {
            if (!EmissionCalculator.Factors.ContainsKey(f.FuelKey))
                return UnprocessableEntity(new { message = $"Unknown fuel type: {f.FuelKey}" });
            if (f.Mass is <= 0 or > MaxFuelMass)
                return UnprocessableEntity(new { message = "Fuel amount must be greater than zero." });
            var fuelCategory = string.IsNullOrWhiteSpace(f.Category) ? "EU–EU" : CanonicalCategory(f.Category);
            if (fuelCategory is null)
                return UnprocessableEntity(new { message = $"Unknown voyage category: {f.Category}" });
            if (CanonicalMachine(f.Machine) is not { } fuelMachine)
                return UnprocessableEntity(new { message = $"Unknown machine type: {f.Machine}" });
            var activity = OptionalText(f.PortActivity) ?? portActivity;
            if (PortMetadataError(isPort, activity, null) is { } activityError)
                return UnprocessableEntity(new { message = activityError });
            fuels.Add(new FuelEntry
            {
                FuelKey = f.FuelKey, Mass = f.Mass,
                Machine = fuelMachine,
                Category = fuelCategory,
                RedII = f.RedII, PortActivity = activity,
            });
        }
        var commonActivity = fuels[0].PortActivity;
        var voyage = new Voyage
        {
            ShipId = period.ShipId, CompanyId = org!.Id,
            DeparturePort = req.DeparturePort ?? "", ArrivalPort = req.ArrivalPort ?? "",
            DepartureDate = req.DepartureDate, ArrivalDate = req.ArrivalDate,
            DepartureTime = req.DepartureTime, ArrivalTime = req.ArrivalTime,
            PortActivity = fuels.All(f => f.PortActivity == commonActivity) ? commonActivity : null,
            PortCountry = portCountry,
            DistanceNm = req.DistanceNm, SeaHours = req.SeaHours,
            FuelEntries = fuels,
        };
        db.Voyages.Add(voyage);
        // B2: dönem verilmezse bugünün yılı değil, kaydın kendi yılı (sefer: varış · liman: varış ATA)
        var records = await BuildCalculationRecordsAsync(voyage, req.EtsYear == 0 ? req.ArrivalDate.Year : req.EtsYear, req.IceClass);
        await db.SaveChangesAsync();

        return Created($"/api/fleet/ships/{imo}/voyages", new
        {
            voyage.Id,
            snapshotHash = records.Count > 0 ? records[0].InputSnapshot.Hash : null,
            records = records.Select(c => new { regime = c.Regime.ToString(), c.Total, c.Period, c.ScopeNote }),
        });
    }

    public record VoyageCsvRequest(string Csv, int EtsYear, bool IceClass, bool PortOnly = false);

    /// <summary>
    /// Sefer emisyonlarını TOPLU yükler (THETIS "Upload file of voyage emissions"). Noktalı virgülle (;)
    /// ayrılmış CSV; başlık satırı sütun adlarını verir (makine adları virgül içerebildiği için ; tercih edildi).
    /// Her satır = bir sefer (tek yakıt satırı). Her sefer için M3 anlık görüntü + 3 rejim hesabı üretilir.
    /// </summary>
    [HttpPost("ships/{imo}/voyages/upload")]
    public async Task<IActionResult> UploadVoyages(string imo, VoyageCsvRequest req)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;

        var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .FirstOrDefaultAsync(rp => rp.Ship.Imo == imo && rp.CompanyId == org!.Id
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (period is null) return NotFound(new { message = "You have no active responsibility for this ship." });

        if (string.IsNullOrWhiteSpace(req.Csv)) return BadRequest(new { message = "The file is empty." });
        var lines = req.Csv.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length < 2) return BadRequest(new { message = "A header and at least one data line are required." });

        var header = lines[0].Split(';').Select(h => h.Trim().ToLowerInvariant()).ToList();
        int Col(string n) => header.IndexOf(n);
        int iDep = Col("departureport"), iArr = Col("arrivalport"), iDd = Col("departuredate"), iAd = Col("arrivaldate"),
            iDist = Col("distancenm"), iFuel = Col("fuelkey"), iMass = Col("mass"), iCat = Col("category"), iMach = Col("machine");
        int iDt = Col("departuretime"), iAt = Col("arrivaltime"), iActivity = Col("portactivity"), iCountry = Col("portcountry");
        if (iFuel < 0 || iMass < 0)
            return UnprocessableEntity(new { message = "The header must contain at least the 'fuelKey;mass' columns." });

        static bool ValidTime(string? value) => value is null
            || TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

        int created = 0;
        var errors = new List<string>();
        // Ş5: aynı sefer satırı (limanlar, tarih-saatler, yakıt, kütle, kategori, makine) ikinci kez kaydedilmez
        static string RowKey(string dep, string arr, DateOnly dd, string? dt, DateOnly ad, string? at, string fuel, decimal mass, string cat, string mach) =>
            string.Join('|', dep.Trim().ToUpperInvariant(), arr.Trim().ToUpperInvariant(), dd.ToString("yyyy-MM-dd"), dt ?? "", ad.ToString("yyyy-MM-dd"), at ?? "",
                fuel, mass.ToString("0.######", CultureInfo.InvariantCulture), cat, mach);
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
            if (!TryCsvNumber(Get(iMass), out var mass, out var massError)) { errors.Add($"Line {r + 1}: mass — {massError}."); continue; }
            if (mass is <= 0 or > MaxFuelMass) { errors.Add($"Line {r + 1}: mass must be greater than zero."); continue; }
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
            var rawCategory = Get(iCat);
            var category = rawCategory.Length == 0 ? "" : CanonicalCategory(rawCategory) ?? "?";
            if (category == "?") { errors.Add($"Line {r + 1}: unknown category '{rawCategory}'."); continue; }
            if (CanonicalMachine(Get(iMach)) is not { } machine) { errors.Add($"Line {r + 1}: unknown machine '{Get(iMach)}'."); continue; }
            if (req.PortOnly && category.Length > 0 && !category.Equals(InPortCategory, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"Line {r + 1}: port emission category must be '{InPortCategory}'.");
                continue;
            }
            category = req.PortOnly ? InPortCategory : OptionalText(category) ?? "EU–EU";
            var portActivity = OptionalText(Get(iActivity));
            var portCountry = OptionalText(Get(iCountry))?.ToUpperInvariant();
            if (PortMetadataError(category == InPortCategory, portActivity, portCountry) is { } metadataError)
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
            if (DateOrderError(category == InPortCategory, depDate, departureTime, arrDate, arrivalTime) is { } orderError)
            {
                errors.Add($"Line {r + 1}: {orderError}");
                continue;
            }

            if (!known.Add(RowKey(Get(iDep), Get(iArr), depDate, departureTime, arrDate, arrivalTime, fuelKey, mass, category, machine)))
            {
                errors.Add($"Line {r + 1}: this voyage line is already recorded.");
                continue;
            }

            var voyage = new Voyage
            {
                ShipId = period.ShipId, CompanyId = org!.Id,
                DeparturePort = Get(iDep), ArrivalPort = Get(iArr),
                DepartureDate = depDate, ArrivalDate = arrDate, DepartureTime = departureTime, ArrivalTime = arrivalTime,
                PortActivity = portActivity, PortCountry = portCountry, DistanceNm = dist,
                FuelEntries = new List<FuelEntry> { new()
                {
                    FuelKey = fuelKey, Mass = mass,
                    Machine = machine,
                    Category = category, PortActivity = portActivity,
                } },
            };
            db.Voyages.Add(voyage);
            // B2: dönem her satırın kendi tarihinden (bugünün yılı değil); arayüz yıl göndermez (EtsYear = 0)
            var rowYear = req.EtsYear == 0 ? arrDate.Year : req.EtsYear;
            await BuildCalculationRecordsAsync(voyage, rowYear, req.IceClass); // anlık görüntü + 3 rejim kaydı
            created++;
        }
        await db.SaveChangesAsync();
        return Ok(new { created, failed = errors.Count, errors });
    }

    public record DeletePortEmissionsRequest(List<Guid> Ids);

    [HttpPost("ships/{imo}/port-emissions/delete")]
    public async Task<IActionResult> DeletePortEmissions(string imo, DeletePortEmissionsRequest req)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;

        if (req.Ids is null || req.Ids.Count == 0 || req.Ids.Contains(Guid.Empty))
            return BadRequest(new { message = "Select the port emissions to delete." });

        var ids = req.Ids.Distinct().ToArray();
        var companyId = org!.Id;
        var today = Today;
        var activePeriods = db.ResponsibilityPeriods.Where(rp => rp.CompanyId == companyId
            && rp.StartDate <= today && (rp.EndDate == null || rp.EndDate > today));
        var selected = db.Voyages.Where(v => ids.Contains(v.Id) && v.CompanyId == companyId && v.Ship.Imo == imo
            && activePeriods.Any(rp => rp.ShipId == v.ShipId)
            && v.FuelEntries.Any() && !v.FuelEntries.Any(f => f.Category != InPortCategory));
        if (await selected.CountAsync() != ids.Length)
            return NotFound(new { message = "One or more of the selected port emissions could not be found." });

        // Rapor toplamı oluşturulduğunda sabitlenir. Kaynağı silmek raporun hesap iziyle tutarsızlık yaratır.
        var deletable = selected.Where(v => !db.CalculationRecords.Any(c => c.VoyageId == v.Id
            && db.EmissionReports.Any(r => r.ShipId == v.ShipId && r.Period == c.Period && r.Regime == c.Regime)));

        await using var transaction = await db.Database.BeginTransactionAsync();
        // Bağlı yakıt ve hesap satırları FK cascade ile aynı işlemde silinir. Girdi anlık görüntüleri korunur.
        var deleted = await deletable.ExecuteDeleteAsync();
        if (deleted != ids.Length)
            return Conflict(new { message = "At least one of the selected records is linked to a report or has changed. No records were deleted." });

        await transaction.CommitAsync();
        return Ok(new { deleted });
    }

    public record DeleteVoyageEmissionsRequest(List<Guid> Ids);

    /// <summary>Sefer emisyonlarını siler (liman emisyonları hariç; rapora bağlı kayıtlar silinmez).</summary>
    [HttpPost("ships/{imo}/voyage-emissions/delete")]
    public async Task<IActionResult> DeleteVoyageEmissions(string imo, DeleteVoyageEmissionsRequest req)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;

        if (req.Ids is null || req.Ids.Count == 0 || req.Ids.Contains(Guid.Empty))
            return BadRequest(new { message = "Select the voyage emissions to delete." });

        var ids = req.Ids.Distinct().ToArray();
        var companyId = org!.Id;
        var today = Today;
        var activePeriods = db.ResponsibilityPeriods.Where(rp => rp.CompanyId == companyId
            && rp.StartDate <= today && (rp.EndDate == null || rp.EndDate > today));
        var selected = db.Voyages.Where(v => ids.Contains(v.Id) && v.CompanyId == companyId && v.Ship.Imo == imo
            && activePeriods.Any(rp => rp.ShipId == v.ShipId)
            && (!v.FuelEntries.Any() || v.FuelEntries.Any(f => f.Category != InPortCategory)));
        if (await selected.CountAsync() != ids.Length)
            return NotFound(new { message = "One or more of the selected voyage emissions could not be found." });

        var deletable = selected.Where(v => !db.CalculationRecords.Any(c => c.VoyageId == v.Id
            && db.EmissionReports.Any(r => r.ShipId == v.ShipId && r.Period == c.Period && r.Regime == c.Regime)));

        await using var transaction = await db.Database.BeginTransactionAsync();
        var deleted = await deletable.ExecuteDeleteAsync();
        if (deleted != ids.Length)
            return Conflict(new { message = "At least one of the selected records is linked to a report or has changed. No records were deleted." });

        await transaction.CommitAsync();
        return Ok(new { deleted });
    }

    /// <summary>
    /// Sefer için DEĞİŞMEZ girdi anlık görüntüsü (YG-042) + rejim başına kalıcı hesaplama kaydı
    /// (aktif rejim profili sürümüne bağlı; YG-041/045). Yeni kayıtlar context'e eklenir (SaveChanges çağıran yapar).
    /// </summary>
    private async Task<List<CalculationRecord>> BuildCalculationRecordsAsync(Voyage voyage, int year, bool ice)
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

        var profiles = await db.RegimeProfiles
            .Where(p => p.Approved && p.ValidFrom <= Today && (p.ValidTo == null || p.ValidTo > Today))
            .ToListAsync();
        var scopeNote = string.Join(" + ", voyage.FuelEntries.Select(f => f.Category).Distinct());

        var records = new List<CalculationRecord>();
        foreach (var rr in VoyageEmissions.Compute(voyage, year, ice))
        {
            var regime = Enum.Parse<Regime>(rr.Regime);
            var profile = profiles.FirstOrDefault(p => p.Regime == regime);
            if (profile is null) continue; // profil tohumla garanti; yoksa atla
            var record = new CalculationRecord
            {
                VoyageId = voyage.Id, Regime = regime,
                RegimeProfileId = profile.Id, RegimeProfile = profile,
                InputSnapshotId = snapshot.Id, InputSnapshot = snapshot,
                Period = year, Total = rr.Total, ScopeNote = scopeNote,
            };
            db.CalculationRecords.Add(record);
            records.Add(record);
        }
        return records;
    }

    /// <summary>Geminin seferleri + her sefer için KALICI hesaplama kayıtları (profil sürümü + girdi özeti).</summary>
    [HttpGet("ships/{imo}/voyages")]
    public async Task<IActionResult> ShipVoyages(string imo)
    {
        // şirket kendi gemisi · doğrulayıcı atandığı gemide salt okunur (sorumlu şirketin seferleri)
        var (_, org, error) = await GetShipForReadAsync(imo, HttpContext.RequestAborted);
        if (error is not null) return error;

        var voyages = await db.Voyages.Include(v => v.FuelEntries)
            .Where(v => v.Ship.Imo == imo && v.CompanyId == org!.Id)
            .OrderByDescending(v => v.DepartureDate).ToListAsync();
        var ids = voyages.Select(v => v.Id).ToList();
        var records = await db.CalculationRecords.Include(c => c.RegimeProfile).Include(c => c.InputSnapshot)
            .Where(c => ids.Contains(c.VoyageId)).ToListAsync();

        var result = voyages.Select(v => new
        {
            v.Id, v.DeparturePort, v.ArrivalPort, v.DepartureDate, v.ArrivalDate,
            v.DepartureTime, v.ArrivalTime, v.PortActivity, v.PortCountry, v.DistanceNm, v.SeaHours,
            // FuelEU "Through Ice": seferin son hesap girdisindeki buz işareti
            iceClass = records.Where(c => c.VoyageId == v.Id).OrderByDescending(c => c.ComputedAt)
                .Select(c => c.InputSnapshot.Payload).FirstOrDefault() is { } payload
                && JsonSerializer.Deserialize<AnnualSourceInput>(payload, AnnualJson)?.IceClass == true,
            fuels = v.FuelEntries.Select(f => new { f.FuelKey, f.Mass, f.Category, f.Machine, portActivity = f.PortActivity ?? v.PortActivity }),
            records = records.Where(c => c.VoyageId == v.Id).Select(c => new
            {
                regime = c.Regime.ToString(), c.Total, c.Period, c.ScopeNote,
                ruleVersion = c.RegimeProfile.RuleVersion, methodVersion = c.RegimeProfile.MethodVersion,
                factorSource = c.RegimeProfile.FactorSource, inputHash = c.InputSnapshot.Hash, c.ComputedAt,
            }),
        });
        return Ok(new { count = voyages.Count, voyages = result });
    }
}
