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
        decimal? DistanceNm, decimal? SeaHours, List<FuelEntryRequest> Fuels, int EtsYear, bool IceClass,
        string? DepartureTime = null, string? ArrivalTime = null);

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
            DepartureTime = req.DepartureTime, ArrivalTime = req.ArrivalTime,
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

        var records = await BuildCalculationRecordsAsync(voyage, req.EtsYear == 0 ? Today.Year : req.EtsYear, req.IceClass);
        await db.SaveChangesAsync();

        return Created($"/api/fleet/ships/{imo}/voyages", new
        {
            voyage.Id,
            snapshotHash = records.Count > 0 ? records[0].InputSnapshot.Hash : null,
            records = records.Select(c => new { regime = c.Regime.ToString(), c.Total, c.Period, c.ScopeNote }),
        });
    }

    public record VoyageCsvRequest(string Csv, int EtsYear, bool IceClass);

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
        if (period is null) return NotFound(new { message = "Bu gemide aktif sorumluluğunuz yok." });

        if (string.IsNullOrWhiteSpace(req.Csv)) return BadRequest(new { message = "Boş dosya." });
        var lines = req.Csv.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length < 2) return BadRequest(new { message = "Başlık + en az bir veri satırı gerekli." });

        var header = lines[0].Split(';').Select(h => h.Trim().ToLowerInvariant()).ToList();
        int Col(string n) => header.IndexOf(n);
        int iDep = Col("departureport"), iArr = Col("arrivalport"), iDd = Col("departuredate"), iAd = Col("arrivaldate"),
            iDist = Col("distancenm"), iFuel = Col("fuelkey"), iMass = Col("mass"), iCat = Col("category"), iMach = Col("machine");
        if (iFuel < 0 || iMass < 0)
            return UnprocessableEntity(new { message = "Başlıkta en az 'fuelKey;mass' sütunları olmalı." });

        int year = req.EtsYear == 0 ? Today.Year : req.EtsYear;
        int created = 0;
        var errors = new List<string>();
        for (int r = 1; r < lines.Length; r++)
        {
            var c = lines[r].Split(';');
            string Get(int i) => i >= 0 && i < c.Length ? c[i].Trim() : "";
            var fuelKey = Get(iFuel);
            if (!EmissionCalculator.Factors.ContainsKey(fuelKey)) { errors.Add($"Satır {r + 1}: bilinmeyen yakıt '{fuelKey}'"); continue; }
            if (!decimal.TryParse(Get(iMass), NumberStyles.Any, CultureInfo.InvariantCulture, out var mass)) { errors.Add($"Satır {r + 1}: geçersiz kütle"); continue; }
            var depDate = DateOnly.TryParse(Get(iDd), CultureInfo.InvariantCulture, out var dd) ? dd : Today;
            var arrDate = DateOnly.TryParse(Get(iAd), CultureInfo.InvariantCulture, out var ad) ? ad : depDate;
            decimal? dist = decimal.TryParse(Get(iDist), NumberStyles.Any, CultureInfo.InvariantCulture, out var dv) ? dv : null;

            var voyage = new Voyage
            {
                ShipId = period.ShipId, CompanyId = org!.Id,
                DeparturePort = Get(iDep), ArrivalPort = Get(iArr),
                DepartureDate = depDate, ArrivalDate = arrDate, DistanceNm = dist,
                FuelEntries = new List<FuelEntry> { new()
                {
                    FuelKey = fuelKey, Mass = mass,
                    Machine = string.IsNullOrWhiteSpace(Get(iMach)) ? "Not applicable" : Get(iMach),
                    Category = string.IsNullOrWhiteSpace(Get(iCat)) ? "EU–EU" : Get(iCat),
                } },
            };
            db.Voyages.Add(voyage);
            await BuildCalculationRecordsAsync(voyage, year, req.IceClass); // anlık görüntü + 3 rejim kaydı
            created++;
        }
        await db.SaveChangesAsync();
        return Ok(new { created, failed = errors.Count, errors });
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
        var (org, error) = await GetCompanyAsync();
        if (error is not null) return error;

        bool mine = await db.ResponsibilityPeriods.AnyAsync(rp => rp.Ship.Imo == imo && rp.CompanyId == org!.Id
            && rp.StartDate <= Today && (rp.EndDate == null || rp.EndDate > Today));
        if (!mine) return NotFound(new { message = "Bu gemide aktif sorumluluğunuz yok." });

        var voyages = await db.Voyages.Include(v => v.FuelEntries)
            .Where(v => v.Ship.Imo == imo && v.CompanyId == org!.Id)
            .OrderByDescending(v => v.DepartureDate).ToListAsync();
        var ids = voyages.Select(v => v.Id).ToList();
        var records = await db.CalculationRecords.Include(c => c.RegimeProfile).Include(c => c.InputSnapshot)
            .Where(c => ids.Contains(c.VoyageId)).ToListAsync();

        var result = voyages.Select(v => new
        {
            v.Id, v.DeparturePort, v.ArrivalPort, v.DepartureDate, v.ArrivalDate,
            v.DepartureTime, v.ArrivalTime, v.DistanceNm,
            fuels = v.FuelEntries.Select(f => new { f.FuelKey, f.Mass, f.Category, f.Machine }),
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
