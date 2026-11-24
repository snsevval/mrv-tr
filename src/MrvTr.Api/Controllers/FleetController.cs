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
public class FleetController(MrvTrDbContext db, UserManager<ApplicationUser> userManager) : ControllerBase
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    public record RegisterShipRequest(string Imo, string Name, string? ShipType, string? Flag);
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

        var shipIds = await db.ResponsibilityPeriods
            .Where(rp => rp.CompanyId == org!.Id && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today))
            .Select(rp => rp.ShipId).Distinct().ToListAsync();

        var ships = await db.Ships.Where(s => shipIds.Contains(s.Id)).OrderBy(s => s.Imo).ToListAsync();

        var assignments = await db.VerifierAssignments
            .Where(a => shipIds.Contains(a.ShipId) && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today))
            .Select(a => new { a.Id, a.ShipId, a.VerifierId, VerifierName = a.Verifier.Name, a.Regime })
            .ToListAsync();

        var result = ships.Select(s => new
        {
            s.Id, s.Imo, s.Name, s.ShipType, s.Flag,
            assignments = assignments
                .Where(a => a.ShipId == s.Id)
                .Select(a => new { a.Id, a.VerifierId, a.VerifierName, regime = a.Regime })
        });

        return Ok(new { count = ships.Count, ships = result });
    }

    // --- Atanabilir doğrulayıcılar: o an AKTİF 'Yetkili' kuruluşlar (+ hangi rejimlerde) ---
    [HttpGet("verifiers")]
    public async Task<IActionResult> AuthorizedVerifiers()
    {
        var (_, error) = await GetCompanyAsync();
        if (error is not null) return error;

        var auths = await db.VerifierAuthorizations
            .Where(va => va.Status == VerifierAuthorizationStatus.Yetkili
                && va.StartDate <= Today && (va.EndDate == null || va.EndDate > Today))
            .Select(va => new { va.VerifierId, VerifierName = va.Verifier.Name, va.Regime })
            .ToListAsync();

        var verifiers = auths
            .GroupBy(a => new { a.VerifierId, a.VerifierName })
            .Select(g => new { id = g.Key.VerifierId, name = g.Key.VerifierName, regimes = g.Select(x => x.Regime).ToList() });

        return Ok(new { verifiers });
    }

    // --- Gemiyi filoya kaydet (yeni sorumluluk dönemi; şirket değişimi dahil) ---
    [HttpPost("ships")]
    public async Task<IActionResult> RegisterShip(RegisterShipRequest req)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;

        var imo = (req.Imo ?? "").Trim();
        if (imo.Length is < 7 or > 10 || !imo.All(char.IsDigit))
            return BadRequest(new { message = "Geçersiz IMO numarası (7–10 hane)." });
        if (string.IsNullOrWhiteSpace(req.Name))
            return BadRequest(new { message = "Gemi adı gerekli." });

        var ship = await db.Ships.FirstOrDefaultAsync(s => s.Imo == imo);
        if (ship is not null)
        {
            // Aynı anda tek sorumlu şirket: gemi başka aktif dönemdeyse reddet (önce bırakılmalı)
            bool activeElsewhere = await db.ResponsibilityPeriods.AnyAsync(rp =>
                rp.ShipId == ship.Id && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
            if (activeElsewhere)
                return Conflict(new { message = "Bu gemi şu an başka bir aktif sorumluluk döneminde." });
        }
        else
        {
            ship = new Ship { Imo = imo, Name = req.Name.Trim(), ShipType = req.ShipType?.Trim(), Flag = req.Flag?.Trim() };
            db.Ships.Add(ship);
        }

        db.ResponsibilityPeriods.Add(new ResponsibilityPeriod { Ship = ship, CompanyId = org!.Id, StartDate = Today });
        await db.SaveChangesAsync();
        return Created($"/api/fleet/ships/{ship.Imo}", new { ship.Id, ship.Imo, ship.Name });
    }

    // --- Sorumluluğu bırak (dönemi kapat + o gemideki aktif atamaları da kapat) ---
    [HttpPost("ships/{imo}/release")]
    public async Task<IActionResult> ReleaseShip(string imo)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;

        var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .FirstOrDefaultAsync(rp => rp.Ship.Imo == imo && rp.CompanyId == org!.Id
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (period is null) return NotFound(new { message = "Bu gemide aktif sorumluluğunuz yok." });

        period.EndDate = Today;

        // Atama sorumluluğa bağlıdır: sorumluluk biterken aktif atamalar da kapanır
        var active = await db.VerifierAssignments
            .Where(a => a.ShipId == period.ShipId && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today))
            .ToListAsync();
        foreach (var a in active) a.EndDate = Today;

        await db.SaveChangesAsync();
        return Ok(new { message = "Sorumluluk bırakıldı.", imo });
    }

    // --- Doğrulayıcı ata (yalnız o rejimde AKTİF 'Yetkili' kuruluş) ---
    [HttpPost("ships/{imo}/assign-verifier")]
    public async Task<IActionResult> AssignVerifier(string imo, AssignVerifierRequest req)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;

        var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .FirstOrDefaultAsync(rp => rp.Ship.Imo == imo && rp.CompanyId == org!.Id
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (period is null) return NotFound(new { message = "Bu gemide aktif sorumluluğunuz yok." });

        var verifier = await db.Organizations
            .FirstOrDefaultAsync(o => o.Id == req.VerifierId && o.Type == OrganizationType.Dogrulayici);
        if (verifier is null) return BadRequest(new { message = "Doğrulayıcı kuruluş bulunamadı." });

        // Rapor: yalnız o rejimde AKTİF 'Yetkili' durumu olan kuruluş atanabilir
        bool authorized = await db.VerifierAuthorizations.AnyAsync(va =>
            va.VerifierId == verifier.Id && va.Regime == req.Regime
            && va.Status == VerifierAuthorizationStatus.Yetkili
            && va.StartDate <= Today && (va.EndDate == null || va.EndDate > Today));
        if (!authorized)
            return UnprocessableEntity(new { message = "Bu kuruluş seçilen rejimde yetkili değil." });

        bool exists = await db.VerifierAssignments.AnyAsync(a =>
            a.ShipId == period.ShipId && a.Regime == req.Regime
            && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today));
        if (exists)
            return Conflict(new { message = "Bu gemi/rejim için zaten aktif bir atama var." });

        db.VerifierAssignments.Add(new VerifierAssignment
        {
            ShipId = period.ShipId, VerifierId = verifier.Id, Regime = req.Regime, StartDate = Today
        });
        await db.SaveChangesAsync();
        return Created("", new { message = "Doğrulayıcı atandı." });
    }

    // --- Atamayı bitir (gemi × rejim) ---
    [HttpPost("ships/{imo}/unassign-verifier")]
    public async Task<IActionResult> UnassignVerifier(string imo, RegimeRequest req)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;

        // Güvenlik: gemi benim aktif sorumluluğumda olmalı
        bool mine = await db.ResponsibilityPeriods.AnyAsync(rp => rp.Ship.Imo == imo && rp.CompanyId == org!.Id
            && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (!mine) return NotFound(new { message = "Bu gemide aktif sorumluluğunuz yok." });

        var assignment = await db.VerifierAssignments.Include(a => a.Ship)
            .FirstOrDefaultAsync(a => a.Ship.Imo == imo && a.Regime == req.Regime
                && a.StartDate <= Today && (a.EndDate == null || a.EndDate > Today));
        if (assignment is null) return NotFound(new { message = "Aktif atama bulunamadı." });

        assignment.EndDate = Today;
        await db.SaveChangesAsync();
        return Ok(new { message = "Atama bitirildi." });
    }

    // ===================== M3: Ortak faaliyet kaydı (Sefer) + rejim hesabı =====================
    public record FuelEntryRequest(string FuelKey, decimal Mass, string? Machine, string? Category, bool RedII);
    public record VoyageRequest(
        string? DeparturePort, string? ArrivalPort, DateOnly DepartureDate, DateOnly ArrivalDate,
        decimal? DistanceNm, decimal? SeaHours, List<FuelEntryRequest> Fuels, int EtsYear, bool IceClass);

    /// <summary>Gemiye sefer kaydeder (ORTAK faaliyet kaydı, bir kez) → üç rejim sonucu (YG-028/029).</summary>
    [HttpPost("ships/{imo}/voyages")]
    public async Task<IActionResult> RecordVoyage(string imo, VoyageRequest req)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;

        var period = await db.ResponsibilityPeriods.Include(rp => rp.Ship)
            .FirstOrDefaultAsync(rp => rp.Ship.Imo == imo && rp.CompanyId == org!.Id
                && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (period is null) return NotFound(new { message = "Bu gemide aktif sorumluluğunuz yok." });

        if (req.Fuels is null || req.Fuels.Count == 0)
            return BadRequest(new { message = "En az bir yakıt satırı gerekli." });
        foreach (var f in req.Fuels)
            if (!EmissionCalculator.Factors.ContainsKey(f.FuelKey))
                return UnprocessableEntity(new { message = $"Bilinmeyen yakıt türü: {f.FuelKey}" });

        var voyage = new Voyage
        {
            ShipId = period.ShipId, CompanyId = org!.Id,
            DeparturePort = req.DeparturePort ?? "", ArrivalPort = req.ArrivalPort ?? "",
            DepartureDate = req.DepartureDate, ArrivalDate = req.ArrivalDate,
            DistanceNm = req.DistanceNm, SeaHours = req.SeaHours,
            FuelEntries = req.Fuels.Select(f => new FuelEntry
            {
                FuelKey = f.FuelKey, Mass = f.Mass,
                Machine = string.IsNullOrWhiteSpace(f.Machine) ? "Not applicable" : f.Machine!,
                Category = string.IsNullOrWhiteSpace(f.Category) ? "EU–EU" : f.Category!,
                RedII = f.RedII,
            }).ToList(),
        };
        db.Voyages.Add(voyage);
        await db.SaveChangesAsync();

        var results = VoyageEmissions.Compute(voyage, req.EtsYear == 0 ? Today.Year : req.EtsYear, req.IceClass);
        return Created($"/api/fleet/ships/{imo}/voyages", new { voyage.Id, results });
    }

    /// <summary>Geminin seferleri + her sefer için üç rejim sonucu (tek faaliyet kaydından).</summary>
    [HttpGet("ships/{imo}/voyages")]
    public async Task<IActionResult> ShipVoyages(string imo, [FromQuery] int etsYear = 0, [FromQuery] bool ice = false)
    {
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;

        bool mine = await db.ResponsibilityPeriods.AnyAsync(rp => rp.Ship.Imo == imo && rp.CompanyId == org!.Id
            && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (!mine) return NotFound(new { message = "Bu gemide aktif sorumluluğunuz yok." });

        var year = etsYear == 0 ? Today.Year : etsYear;
        var voyages = await db.Voyages.Include(v => v.FuelEntries)
            .Where(v => v.Ship.Imo == imo && v.CompanyId == org!.Id)
            .OrderByDescending(v => v.DepartureDate).ToListAsync();

        var result = voyages.Select(v => new
        {
            v.Id, v.DeparturePort, v.ArrivalPort, v.DepartureDate, v.ArrivalDate, v.DistanceNm,
            fuels = v.FuelEntries.Select(f => new { f.FuelKey, f.Mass, f.Category, f.Machine }),
            results = VoyageEmissions.Compute(v, year, ice),
        });
        return Ok(new { count = voyages.Count, voyages = result });
    }
}
