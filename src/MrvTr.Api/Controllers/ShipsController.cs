using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Api.Controllers;

/// <summary>
/// Gemi listesi — SUNUCU TARAFINDA kuruma/ilişkiye göre süzülür (rapor Böl.16.8, YG-006/060):
///  • Şirket  → yalnız sorumluluk dönemi olan gemiler
///  • Doğrulayıcı → yalnız atandığı gemiler
///  • Yetkili idare → tüm gemiler (gözetim; rapor eklenince 'kendisine sunulmuş' filtresi gelecek)
///  • Sistem yönetimi → iş verisi görmez (YG-007)
/// Arayüz gizlemesine güvenilmez; yetkisiz veri hiç dönmez.
/// </summary>
[Authorize]
[ApiController]
[Route("api/ships")]
public class ShipsController(MrvTrDbContext db, UserManager<ApplicationUser> userManager) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetVisible()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();

        var org = await db.Organizations.FindAsync(user.OrganizationId);
        if (org is null) return Forbid();

        // Erişim ilişkisi ZAMANLIDIR: yalnız bugün AKTİF olan dönem/atama hak doğurur
        // (rapor YG-006/014/016: "dönem/atama bitince yetki kalkar, geçmiş korunur").
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        IQueryable<Ship> query = org.Type switch
        {
            OrganizationType.Sirket =>
                db.ResponsibilityPeriods
                    .Where(rp => rp.CompanyId == org.Id
                        && rp.StartDate <= today && (rp.EndDate == null || rp.EndDate >= today))
                    .Select(rp => rp.Ship).Distinct(),

            OrganizationType.Dogrulayici =>
                db.VerifierAssignments
                    .Where(a => a.VerifierId == org.Id
                        && a.StartDate <= today && (a.EndDate == null || a.EndDate >= today))
                    .Select(a => a.Ship).Distinct(),

            OrganizationType.YetkiliIdare =>
                db.Ships, // M1 yer tutucu: yetki alanı + "kendisine sunulmuş" süzgeci M6'da (rapor Tablo 42)

            _ => db.Ships.Where(_ => false)
        };

        var ships = await query
            .OrderBy(s => s.Imo)
            .Select(s => new { s.Id, s.Imo, s.Name, s.ShipType, s.Flag })
            .ToListAsync();

        return Ok(new { workspace = org.Type.ToString(), count = ships.Count, ships });
    }
}
