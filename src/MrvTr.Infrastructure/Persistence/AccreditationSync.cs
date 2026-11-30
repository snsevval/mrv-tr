using Microsoft.EntityFrameworkCore;
using MrvTr.Domain;

namespace MrvTr.Infrastructure.Persistence;

/// <summary>
/// Aktif akreditasyon kaydının durumu sistemin geri kalanına yansır:
///  • Organization.Nab / AccreditationNumber (künye, ortaklık listeleri) — yalnız Accredited / Pending iken
///  • VerifierAuthorization (MRV · ETS · FuelEU): Accredited → Yetkili, Pending → Basvuruldu, diğerleri → yetki kapanır
/// Atama Yetkili/Basvuruldu ister; MP değerlendirme / ER doğrulama yalnız Yetkili.
/// </summary>
public static class AccreditationSync
{
    private static readonly Regime[] Regimes = [Regime.Mrv, Regime.Ets, Regime.FuelEu];

    public static async Task<AccreditationStatus?> EffectiveStatusAsync(MrvTrDbContext db, Guid verifierId) =>
        await db.VerifierAccreditations.Where(a => a.VerifierId == verifierId && a.IsActive)
            .Select(a => a.Status).FirstOrDefaultAsync();

    public static async Task ApplyAsync(MrvTrDbContext db, Guid verifierId)
    {
        var org = await db.Organizations.FirstAsync(o => o.Id == verifierId);
        var active = await db.VerifierAccreditations.FirstOrDefaultAsync(a => a.VerifierId == verifierId && a.IsActive);
        var status = active?.Status;
        var visible = status is AccreditationStatus.Accredited or AccreditationStatus.Pending;
        org.Nab = visible ? active!.Nab : null;
        org.AccreditationNumber = visible ? active!.Number : null;

        VerifierAuthorizationStatus? want = status switch
        {
            AccreditationStatus.Accredited => VerifierAuthorizationStatus.Yetkili,
            AccreditationStatus.Pending => VerifierAuthorizationStatus.Basvuruldu,
            _ => null,
        };
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var current = await db.VerifierAuthorizations
            .Where(va => va.VerifierId == verifierId && va.StartDate <= today && (va.EndDate == null || va.EndDate > today))
            .ToListAsync();
        foreach (var regime in Regimes)
        {
            var cur = current.Where(c => c.Regime == regime).ToList();
            if (want is not null && cur.Count == 1 && cur[0].Status == want) continue;
            foreach (var c in cur)
            {
                if (c.StartDate == today) db.VerifierAuthorizations.Remove(c);   // aynı gün açılıp kapanan kayıt iz bırakmasın
                else c.EndDate = today;
            }
            if (want is { } w)
                db.VerifierAuthorizations.Add(new VerifierAuthorization { VerifierId = verifierId, Regime = regime, Status = w, StartDate = today });
        }
    }
}
