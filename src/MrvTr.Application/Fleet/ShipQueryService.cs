using MrvTr.Application.Common;
using MrvTr.Application.Messaging;
using MrvTr.Infrastructure.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Fleet;

/// <summary>
/// Gemi listesi — SUNUCU TARAFINDA kuruma/ilişkiye göre süzülür (rapor Böl.16.8, YG-006/060):
///  • Şirket  → yalnız sorumluluk dönemi olan gemiler
///  • Doğrulayıcı → yalnız atandığı gemiler
///  • Yetkili idare → yalnız kendisine sunulmuş rapor ya da plan olan gemiler (Tablo 42; ulusal idarenin yetki alanı
///      bu sistemde ona sunulan belgelerdir); bayrak devleti hesabı → bayrağını taşıyan gemiler
///  • Sistem yönetimi → iş verisi görmez (YG-007)
/// Arayüz gizlemesine güvenilmez; yetkisiz veri hiç dönmez.
/// </summary>
public sealed class ShipQueryService(MrvTrDbContext db, UserManager<ApplicationUser> userManager,
    MrvTr.Application.Reports.ReportAccess reportAccess, MrvTr.Application.Plans.MonitoringPlanService plans)
{
    private static Result<object> Ok(object value) => Result<object>.Success(value);
    private static Result<object> Ok() => Result<object>.Success(Nothing.Value);
    private static Result<object> CreatedAt(string location, object body) => Result<object>.Success(new Common.CreatedAt(location, body));

    public async Task<Result<object>> GetVisible(Actor actor)
    {
        var user = actor.User;
        if (user is null) return Error.Forbidden();

        var org = await db.Organizations.FindAsync(user.OrganizationId);
        if (org is null) return Error.Forbidden();

        // Erişim ilişkisi ZAMANLIDIR: yalnız bugün AKTİF olan dönem/atama hak doğurur
        // (rapor YG-006/014/016: "dönem/atama bitince yetki kalkar, geçmiş korunur").
        // Yarı-açık aralık [StartDate, EndDate): EndDate = bugün ise bugünden itibaren erişim yok.
        var today = TurkeyTime.Today;
        // THETIS Flag State: kayıtlı kullanıcı ülkenin tüm bayraklarını, oluşturulan kullanıcı yalnız atanan bayrakları görür
        string[] flags = [];
        if (org.Type == OrganizationType.YetkiliIdare && !string.IsNullOrWhiteSpace(org.Country) && org.IsApproved)   // askıdaki: hiçbir gemi (H46)
        {
            var claims = await userManager.GetClaimsAsync(user);
            flags = MrvTr.Application.Configuration.ConfigService.UserFlags(org.Country, claims.FirstOrDefault(c => c.Type == MrvTr.Application.Configuration.ConfigService.FlagsClaim)?.Value,
                claims.Any(c => c.Type == MrvTr.Application.Configuration.ConfigService.ClaimPrefix + "createdBy"));
        }

        // idareye sunulmuş belgeler (rapor ve plan görünürlüğüyle aynı kural; alt sorgu olarak)
        var submittedReports = reportAccess.Visible(db.EmissionReports, actor);
        var submittedPlans = plans.Visible(db.MonitoringPlans, actor);
        IQueryable<Ship> query = org.Type switch
        {
            OrganizationType.Sirket =>
                db.ResponsibilityPeriods
                    .Where(rp => rp.CompanyId == org.Id
                        && rp.StartDate <= today && (rp.EndDate == null || rp.EndDate > today))
                    .Select(rp => rp.Ship).Distinct(),

            OrganizationType.Dogrulayici =>
                db.VerifierAssignments
                    .Where(a => (a.VerifierId == org.Id || a.Verifier.ParentOrganizationId == org.Id)
                        && a.StartDate <= today && (a.EndDate == null || a.EndDate > today)
                        // B18: akreditasyonu askıya alınmış / geri çekilmiş doğrulayıcı atandığı gemileri My Fleet'te de görmez
                        && !db.VerifierAccreditations.Any(ac => ac.VerifierId == a.VerifierId && ac.IsActive
                            && (ac.Status == AccreditationStatus.Suspended || ac.Status == AccreditationStatus.Withdrawn)))
                    .Select(a => a.Ship).Distinct(),

            // THETIS Flag State (kayıtla gelen, ülkesi belli bayrak devleti hesabı): bayrağını taşıyan gemiler.
            // Filoyu bayrak devleti değil, gemiye bayrak tanımlayan şirketler kurar.
            OrganizationType.YetkiliIdare when !string.IsNullOrWhiteSpace(org.Country) =>
                db.Ships.Where(s => s.Flag != null && flags.Contains(s.Flag)),
            // RAPORA BİREBİR (Tablo 42, YG-068–071): ulusal idare YALNIZ kendisine SUNULMUŞ (sonradan karara bağlanmış ya da yeni
            // revizyona geçmiş olsa da) rapor ya da plan bulunan gemiyi görür — rapor ve plan görünürlüğüyle aynı kural
            OrganizationType.YetkiliIdare when org.IsApproved =>
                db.Ships.Where(s => submittedReports.Any(r => r.ShipId == s.Id) || submittedPlans.Any(p => p.ShipId == s.Id)),
            OrganizationType.YetkiliIdare =>
                db.Ships.Where(_ => false),

            _ => db.Ships.Where(_ => false)
        };

        var ships = (await query.OrderBy(s => s.Imo).ToListAsync())
            .Select(s => new { s.Id, s.Imo, s.Name, s.ShipType, s.Flag, particulars = ShipParticulars.ToJson(s) })
            .ToList();

        if (org.Type == OrganizationType.Dogrulayici)
        {
            // THETIS doğrulayıcı My Fleet: filoyu şirketler kurar (atama); satırda atanan kapsamlar + kapsamı üstlenen şirket
            var ids = ships.Select(s => s.Id).ToList();
            var asg = await db.VerifierAssignments
                .Where(a => (a.VerifierId == org.Id || a.Verifier.ParentOrganizationId == org.Id) && ids.Contains(a.ShipId) && a.StartDate <= today && (a.EndDate == null || a.EndDate > today))
                .Select(a => new { a.ShipId, a.Regime, verifierName = a.Verifier.Name }).ToListAsync();
            var holders = await db.ResponsibilityPeriods
                .Where(rp => ids.Contains(rp.ShipId) && rp.StartDate <= today && (rp.EndDate == null || rp.EndDate > today))
                .Select(rp => new { rp.ShipId, rp.Scope, rp.CompanyId, company = rp.CompanyName ?? rp.Company.Name, rp.StartDate, rp.Nature }).ToListAsync();
            // H28: doğrulayıcı geminin Company sekmesinde şirketin künyesini görür
            var details = await MrvTr.Application.Fleet.CompanyDetails.LoadAsync(db, holders.Select(h => (h.CompanyId, h.company)));
            var rows = ships.Select(s =>
            {
                var scopes = asg.Where(a => a.ShipId == s.Id).Select(a => LegalScopes.Of(a.Regime)).Distinct().OrderBy(x => x).ToList();
                return new
                {
                    s.Id, s.Imo, s.Name, s.ShipType, s.Flag, s.particulars,
                    scopes = scopes.Select(x => x.ToString()),
                    // hesabın hangi doğrulayıcı kurumu atanmış (Verifier sütunu)
                    assignments = asg.Where(a => a.ShipId == s.Id).Select(a => new { regime = a.Regime.ToString(), a.verifierName }),
                    scopeCompanies = holders.Where(h => h.ShipId == s.Id && scopes.Contains(h.Scope))
                        .Select(h => new { scope = h.Scope.ToString(), h.company, mine = false, nature = h.Nature, effectiveDate = h.StartDate,
                            details = details.GetValueOrDefault((h.CompanyId, h.company)) }),
                };
            }).ToList();
            return Ok(new { workspace = org.Type.ToString(), count = rows.Count, ships = rows });
        }

        if (org.Type == OrganizationType.YetkiliIdare && ships.Count > 0)
        {
            // THETIS Flag State My Fleet: IMO · Alert · Name · Flag · Ship Type · ER Status · VR Status · Reporting Period · Verifier · Company
            var ids = ships.Select(s => s.Id).ToList();
            var companies = await db.ResponsibilityPeriods
                .Where(rp => ids.Contains(rp.ShipId) && rp.Scope == LegalScope.MrvEts && rp.StartDate <= today && (rp.EndDate == null || rp.EndDate > today))
                .Select(rp => new { rp.ShipId, company = rp.CompanyName ?? rp.Company.Name }).ToListAsync();
            var verifiers = await db.VerifierAssignments
                .Where(a => ids.Contains(a.ShipId) && a.Regime != Regime.FuelEu && a.StartDate <= today && (a.EndDate == null || a.EndDate > today))
                .Select(a => new { a.ShipId, verifier = a.Verifier.Name }).ToListAsync();
            // taslak şirket içidir; bayrak devleti gönderilmiş son MRV raporunu, ulusal idare kendisine sunulmuş son raporu görür
            var national = MrvTr.Application.Reports.ReportAccess.IsNationalAuthority(org);
            var reports = national
                ? await reportAccess.Visible(db.EmissionReports, actor).Where(r => ids.Contains(r.ShipId))
                    .Select(r => new { r.Id, r.ShipId, r.Period, r.Status }).ToListAsync()
                : await db.EmissionReports
                    .Where(r => ids.Contains(r.ShipId) && r.Regime != Regime.FuelEu && r.Status != EmissionReportStatus.Taslak)
                    .Select(r => new { r.Id, r.ShipId, r.Period, r.Status }).ToListAsync();
            var rows = ships.Select(s =>
            {
                var er = reports.Where(r => r.ShipId == s.Id).OrderByDescending(r => r.Period).FirstOrDefault();
                return new
                {
                    s.Id, s.Imo, s.Name, s.ShipType, s.Flag,
                    company = companies.FirstOrDefault(c => c.ShipId == s.Id)?.company,
                    verifier = verifiers.FirstOrDefault(v => v.ShipId == s.Id)?.verifier,
                    erStatus = er?.Status.ToString(),
                    period = er?.Period,
                    // B20: doğrulanmış (ve sonrası) rapor bayrak devletince açılabilir; VR/DoC rapor ekranından
                    reportId = national || er is { Status: EmissionReportStatus.Dogrulandi or EmissionReportStatus.IdareyeSunuldu or EmissionReportStatus.IdariKararVerildi }
                        ? er?.Id : (Guid?)null,
                };
            }).ToList();
            return Ok(new { workspace = org.Type.ToString(), count = rows.Count, ships = rows });
        }

        return Ok(new { workspace = org.Type.ToString(), count = ships.Count, ships });
    }
}
