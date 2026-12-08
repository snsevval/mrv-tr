using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Common;
using MrvTr.Domain;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Reports;

/// <summary>
/// Emisyon raporuna kim erişir — kuralların TEK kopyası. Ekran, XML içe aktarım ya da ajan hangi kapıdan gelirse
/// gelsin aynı kurallar uygulanır (yetki matrisi testleri: AuthorizationMatrixTests).
/// </summary>
public sealed class ReportAccess(MrvTrDbContext db)
{
    private static DateOnly Today => TurkeyTime.Today;

    // ---- B17: rapor işlemlerinde yetki raporun DÖNEMİNDEKİ ilişkiye göre (bugüne göre değil) ----
    // Gemiyi bırakan şirket, sorumlu olduğu dönemin (kısmi) raporunu tamamlayabilir; o dönemde atanmış doğrulayıcı doğrulayabilir.
    public static DateOnly ReportFrom(EmissionReport r) => r.PartialFrom ?? new DateOnly(r.Period, 1, 1);
    public static DateOnly ReportTo(EmissionReport r) => r.PartialTo ?? new DateOnly(r.Period, 12, 31);

    /// <summary>Ülkesi olmayan yetkili idare (ulusal idare); bayrak devleti hesabı değil.</summary>
    public static bool IsNationalAuthority(Organization org) => org.Type == OrganizationType.YetkiliIdare && string.IsNullOrWhiteSpace(org.Country);
    /// <summary>Rapor şu an idarenin önünde mi (idareye sunuldu ya da karar verildi).</summary>
    public static bool WithAuthority(EmissionReportStatus s) => s is EmissionReportStatus.IdareyeSunuldu or EmissionReportStatus.IdariKararVerildi;
    /// <summary>İdareye sunuş ve rapor idaredeyken yapılan işlemler: idare bu olayları ve sakladıkları içeriği her zaman görür.</summary>
    public static readonly string[] AuthorityTriggers =
    [
        nameof(ErTrigger.IdareyeSun), nameof(ErTrigger.EkBilgiIste), nameof(ErTrigger.EkBilgiYanitla),
        nameof(ErTrigger.KararOncesiDuzeltmeIste), nameof(ErTrigger.IdariKararVer), nameof(ErTrigger.KararSonrasiDuzelt),
    ];

    /// <summary>
    /// Ulusal idarenin görebileceği olaylar (rapor Böl.16.8, YG-068–071): idareye sunulmuş son revizyona kadarki geçmiş ve idaredeyken
    /// yapılan işlemler. Rapor sonradan yeni revizyona geçtiyse şirketin hazırladığı yeni revizyonun olayları ve içeriği görünmez.
    /// </summary>
    public static bool AuthorityCanSee(EmissionReport r, EmissionReportEvent e)
    {
        var lastSubmission = r.Events.Where(x => !x.Rejected && x.Trigger == nameof(ErTrigger.IdareyeSun)).Select(x => (DateTime?)x.At).Max();
        return AuthorityTriggers.Contains(e.Trigger) || (lastSubmission is { } at && e.At <= at);
    }

    /// <summary>Aktörün görebildiği raporlar.</summary>
    public IQueryable<EmissionReport> Visible(IQueryable<EmissionReport> q, Actor actor) => Visible(q, actor.Organization, actor.FlagScope);

    public IQueryable<EmissionReport> Visible(IQueryable<EmissionReport> q, Organization org, string[]? flagScope)
    {
        switch (org.Type)
        {
            case OrganizationType.Sirket:
                return q.Where(r => r.CompanyId == org.Id);
            case OrganizationType.Dogrulayici:
                // B18: akreditasyonu askıya alınmış / geri çekilmiş doğrulayıcı kurum atandığı gemileri artık görmez
                // (THETIS: Pending akreditasyonla görüntüleme sürer; değerlendirme yalnız Accredited)
                // B17: bugün aktif atama ya da raporun dönem yılını kapsayan atama (gemi bırakılsa da o dönemin raporu doğrulanır)
                var assigned = db.VerifierAssignments.Where(a => (a.VerifierId == org.Id || a.Verifier.ParentOrganizationId == org.Id)
                    && !db.VerifierAccreditations.Any(ac => ac.VerifierId == a.VerifierId && ac.IsActive
                        && (ac.Status == AccreditationStatus.Suspended || ac.Status == AccreditationStatus.Withdrawn)));
                var today = Today;
                // THETIS: doğrulayıcı taslak raporu da takip edebilir (salt okunur; iş akışı butonları kapalı)
                return q.Where(r => assigned.Any(a => a.ShipId == r.ShipId && a.Regime == r.Regime
                    && ((a.StartDate <= today && (a.EndDate == null || a.EndDate > today))
                        || (a.StartDate.Year <= r.Period && (a.EndDate == null || a.EndDate.Value.Year > r.Period
                            || (a.EndDate.Value.Year == r.Period && a.EndDate.Value.DayOfYear > 1))))));
            case OrganizationType.YetkiliIdare:
                if (flagScope is not null)   // bayrak devleti: yalnız kendi bayrağındaki gemiler; doğrulanmış rapor ve sonrası (B20)
                {
                    var flags = flagScope;
                    return q.Where(r => r.Ship.Flag != null && flags.Contains(r.Ship.Flag) && (r.Status == EmissionReportStatus.Dogrulandi
                        || r.Status == EmissionReportStatus.IdareyeSunuldu || r.Status == EmissionReportStatus.IdariKararVerildi));
                }
                // ulusal idare: kendisine sunulmuş rapor; karara bağlanmış ya da sonradan yeni revizyona geçmiş olsa da sunulmuş
                // revizyonları görmeye devam eder (görüntüleme ≠ karar; karar yalnız "idareye sunuldu" durumunda)
                return q.Where(r => r.Status == EmissionReportStatus.IdareyeSunuldu || r.Status == EmissionReportStatus.IdariKararVerildi
                    || r.Events.Any(e => !e.Rejected && e.Trigger == nameof(ErTrigger.IdareyeSun)));
            default:
                return q.Where(_ => false);
        }
    }

    /// <summary>Şirket, raporun döneminde (ya da bugün) gemiden sorumlu mu?</summary>
    public Task<bool> HasReportResponsibility(EmissionReport r, Guid companyId)
    {
        DateOnly from = ReportFrom(r), to = ReportTo(r);
        var scope = LegalScopes.Of(r.Regime);
        var today = Today;   // bugün aktif sorumluluk YA DA raporun dönemiyle çakışan sorumluluk
        return db.ResponsibilityPeriods.AnyAsync(rp => rp.ShipId == r.ShipId && rp.CompanyId == companyId && rp.Scope == scope
            && ((rp.StartDate <= to && (rp.EndDate == null || rp.EndDate > from))
                || (rp.StartDate <= today && (rp.EndDate == null || rp.EndDate > today))));
    }

    /// <summary>Raporun döneminde (ya da bugün) gemiye atanmış doğrulayıcı var mı? verifierId null: herhangi biri.</summary>
    public Task<bool> HasReportAssignment(EmissionReport r, Guid? verifierId)
    {
        DateOnly from = ReportFrom(r), to = ReportTo(r);
        var today = Today;
        return db.VerifierAssignments.AnyAsync(a => a.ShipId == r.ShipId && a.Regime == r.Regime
            && (verifierId == null || a.VerifierId == verifierId || a.Verifier.ParentOrganizationId == verifierId)
            && ((a.StartDate <= to && (a.EndDate == null || a.EndDate > from)) || (a.StartDate <= today && (a.EndDate == null || a.EndDate > today))));
    }

    /// <summary>Raporun doğrulayıcısı bu rejimde akredite (Yetkili) mi? Değerlendirme / doğrulama yalnız akrediteyle.</summary>
    public Task<bool> ReportVerifierAccredited(EmissionReport r, Guid accountId)
    {
        DateOnly from = ReportFrom(r), to = ReportTo(r);
        var today = Today;
        return db.VerifierAssignments.AnyAsync(a => a.ShipId == r.ShipId && a.Regime == r.Regime
            && (a.VerifierId == accountId || a.Verifier.ParentOrganizationId == accountId)
            && ((a.StartDate <= to && (a.EndDate == null || a.EndDate > from)) || (a.StartDate <= today && (a.EndDate == null || a.EndDate > today)))
            && db.VerifierAuthorizations.Any(va => va.VerifierId == a.VerifierId && va.Regime == r.Regime
                && va.Status == VerifierAuthorizationStatus.Yetkili && va.StartDate <= today && (va.EndDate == null || va.EndDate > today)));
    }

    /// <summary>Şirket BUGÜN bu rejimin yasal kapsamında gemiden sorumlu mu?</summary>
    public Task<bool> HasActiveResponsibility(Guid shipId, Guid companyId, Regime regime)
    {
        var today = Today;
        var scope = LegalScopes.Of(regime);
        return db.ResponsibilityPeriods.AnyAsync(rp => rp.ShipId == shipId && rp.CompanyId == companyId && rp.Scope == scope
            && rp.StartDate <= today && (rp.EndDate == null || rp.EndDate > today));
    }

    /// <summary>THETIS: Pending akreditasyonla MP/ER görüntülenir; değerlendirme / doğrulama yalnız Accredited (Yetkili).</summary>
    public Task<bool> AssignedVerifierAccredited(Guid shipId, Regime regime, Guid accountId)
    {
        var today = Today;
        return db.VerifierAssignments.AnyAsync(a => a.ShipId == shipId && a.Regime == regime
            && (a.VerifierId == accountId || a.Verifier.ParentOrganizationId == accountId)
            && a.StartDate <= today && (a.EndDate == null || a.EndDate > today)
            && db.VerifierAuthorizations.Any(va => va.VerifierId == a.VerifierId && va.Regime == regime
                && va.Status == VerifierAuthorizationStatus.Yetkili && va.StartDate <= today && (va.EndDate == null || va.EndDate > today)));
    }

    /// <summary>Gemiye bu rejimde BUGÜN atanmış doğrulayıcı var mı? verifierId null: herhangi biri.</summary>
    public Task<bool> HasActiveAssignment(Guid shipId, Regime regime, Guid? verifierId)
    {
        var today = Today;
        return db.VerifierAssignments.AnyAsync(a => a.ShipId == shipId && a.Regime == regime
            && (verifierId == null || a.VerifierId == verifierId || a.Verifier.ParentOrganizationId == verifierId)
            && a.StartDate <= today && (a.EndDate == null || a.EndDate > today));
    }

    /// <summary>Rapor oluşturma ile kaynak yıllık kaydın silinmesi aynı gemi kilidini kullanır (biri diğerini bekler).</summary>
    public static Task<int> LockShipForReportChangesAsync(MrvTrDbContext db, Guid shipId, CancellationToken token) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT 1 FROM "Ships" WHERE "Id" = {shipId} FOR UPDATE
            """, token);

    /// <summary>FEU raporunda bir işlem yapıldı: mevcut ICB'ler geçersiz (THETIS).</summary>
    public static Task InvalidateIcbAsync(MrvTrDbContext db, Guid reportId) =>
        db.InitialComplianceBalances.Where(i => i.ReportId == reportId && i.Status == IcbStatus.Valid)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, IcbStatus.Invalid));
}
