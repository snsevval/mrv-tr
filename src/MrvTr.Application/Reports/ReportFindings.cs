using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Common;
using MrvTr.Application.Messaging;
using MrvTr.Domain;
using MrvTr.Domain.Activity;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Reports;

/// <param name="VoyageId">İlgili sefer / liman kalışı kaydı (opsiyonel; raporun gemisine ve şirketine ait olmalı).</param>
/// <param name="RequestedAction">Şirketten istenen (opsiyonel).</param>
/// <param name="DueDate">İstenenin son tarihi (opsiyonel).</param>
public sealed record FindingRequest(FindingType? Finding, string? RegulationReference, FindingStatus? Status, string? Description,
    Guid? VoyageId = null, string? RequestedAction = null, DateOnly? DueDate = null);

/// <param name="Voyage">İlgili kaydın kısa etiketi (sefer no · limanlar · tarih); bağlantı yoksa null.</param>
public sealed record FindingView(Guid Id, int Number, string Finding, string? RegulationReference, string Status, string Description,
    DateTime ReportedAt, string ReportedBy, DateTime? EditedAt, string? EditedBy,
    Guid? VoyageId = null, string? Voyage = null, string? RequestedAction = null, DateOnly? DueDate = null,
    string? ReportedByType = null, string? ReportedByOrg = null)
{
    public static FindingView From(ReportFinding f, Voyage? v = null) => new(f.Id, f.Number, f.Finding.ToString(), f.RegulationReference,
        f.Status.ToString(), f.Description, f.ReportedAt, f.ReportedBy, f.EditedAt, f.EditedBy,
        f.VoyageId, v is null ? null : VoyageLabel(v), f.RequestedAction, f.DueDate, f.ReportedByType?.ToString(), f.ReportedByOrg);

    /// <summary>Dilden bağımsız kısa etiket: "V031 · NLRTM · 10.03–11.03.2026" (liman kalışı) ya da "V031 · GBFXT → NLRTM · …" (sefer).</summary>
    public static string VoyageLabel(Voyage v)
    {
        var route = v.DeparturePort == v.ArrivalPort ? v.ArrivalPort : $"{v.DeparturePort} → {v.ArrivalPort}";
        var (a, b) = (v.DepartureDate, v.ArrivalDate);
        var (from, to) = a <= b ? (a, b) : (b, a);   // liman kalışında kalkış tarihi varıştan sonradır
        var dates = from == to ? to.ToString("dd.MM.yyyy") : $"{from:dd.MM}–{to:dd.MM.yyyy}";
        return string.Join(" · ", new[] { v.VoyageNo, route, dates }.Where(x => !string.IsNullOrWhiteSpace(x)));
    }
}

public sealed record FindingList(IEnumerable<FindingView> Findings);

/// <summary>Bir sefere bağlı bulgu (harita / sefer listesi): raporun rejimi, dönemi ve durumu ile.</summary>
public sealed record VoyageFindingView(Guid ReportId, string Regime, int Period, string ReportStatus, FindingView Finding);

/// <summary>
/// THETIS "Misstatements or Non-conformities": rapora erişen şirket ve atanmış doğrulayıcı ekler / düzenler;
/// idare sunulmuş raporda okur.
/// </summary>
public sealed class ReportFindings(MrvTrDbContext db, ReportAccess access, MessageBoard board)
{
    public async Task<Result<FindingList>> ListAsync(Actor actor, Guid id)
    {
        // İdare, kendisine sunulmuş raporun bulgularını salt okunur görür (ekleme / düzenleme şirket ve doğrulayıcıda)
        if (!await access.Visible(db.EmissionReports, actor).AnyAsync(r => r.Id == id)) return Error.NotFound();
        var list = await db.ReportFindings.Where(f => f.ReportId == id).OrderByDescending(f => f.ReportedAt).ToListAsync();
        var voyages = await VoyagesOf(list);
        return new FindingList(list.Select(f => FindingView.From(f, f.VoyageId is { } v ? voyages.GetValueOrDefault(v) : null)).ToList());
    }

    /// <summary>
    /// Geminin sefer / liman kalışı kayıtlarına bağlı bulgular (harita kartı, sefer paneli). Yalnız aktörün görebildiği raporların
    /// bulguları döner (şirket kendi raporları, doğrulayıcı atandığı raporlar; rapor listesiyle aynı kural).
    /// </summary>
    public async Task<Result<object>> ForShipAsync(Actor actor, string imo)
    {
        var rows = await (from f in db.ReportFindings
                          join r in access.Visible(db.EmissionReports, actor) on f.ReportId equals r.Id
                          join s in db.Ships on r.ShipId equals s.Id
                          where s.Imo == imo && f.VoyageId != null
                          orderby f.ReportedAt descending
                          select new { f, r.Id, r.Regime, r.Period, r.Status }).ToListAsync();
        var voyages = await VoyagesOf(rows.Select(x => x.f));
        return new
        {
            findings = rows.Select(x => new VoyageFindingView(x.Id, x.Regime.ToString(), x.Period, x.Status.ToString(),
                FindingView.From(x.f, voyages.GetValueOrDefault(x.f.VoyageId!.Value)))).ToList(),
        };
    }

    private async Task<Dictionary<Guid, Voyage>> VoyagesOf(IEnumerable<ReportFinding> findings)
    {
        var ids = findings.Where(f => f.VoyageId != null).Select(f => f.VoyageId!.Value).Distinct().ToList();
        return ids.Count == 0 ? [] : await db.Voyages.AsNoTracking().Where(v => ids.Contains(v.Id)).ToDictionaryAsync(v => v.Id);
    }

    /// <summary>İlgili kayıt raporun gemisine ve şirketine ait mi? (başka geminin / şirketin seferi bağlanamaz)</summary>
    private async Task<Error?> CheckVoyageAsync(Guid reportId, Guid? voyageId)
    {
        if (voyageId is null) return null;
        var report = await db.EmissionReports.AsNoTracking().FirstAsync(r => r.Id == reportId);
        var ok = await db.Voyages.AnyAsync(v => v.Id == voyageId && v.ShipId == report.ShipId && v.CompanyId == report.CompanyId);
        return ok ? null : Error.Invalid("The related voyage must be a voyage or port stay of this report's ship and company.");
    }

    private static void Apply(ReportFinding f, FindingRequest req)
    {
        f.Finding = req.Finding!.Value; f.Status = req.Status!.Value; f.Description = req.Description!.Trim();
        f.RegulationReference = string.IsNullOrWhiteSpace(req.RegulationReference) ? null : req.RegulationReference.Trim();
        f.VoyageId = req.VoyageId;
        f.RequestedAction = string.IsNullOrWhiteSpace(req.RequestedAction) ? null : req.RequestedAction.Trim();
        f.DueDate = req.DueDate;
    }

    /// <summary>Doğrulayıcı bir sefere bağlı açık bulgu kaydedince şirketin kullanıcılarına mesaj panosundan bildirilir.</summary>
    private async Task NotifyAsync(Actor actor, ReportFinding f)
    {
        if (actor.OrganizationType != OrganizationType.Dogrulayici || f.Status != FindingStatus.Open) return;
        var r = await db.EmissionReports.AsNoTracking().Include(x => x.Ship).FirstAsync(x => x.Id == f.ReportId);
        var voyage = f.VoyageId is { } vid ? await db.Voyages.AsNoTracking().FirstOrDefaultAsync(v => v.Id == vid) : null;
        var text = $"Verifier {actor.Organization.Name} recorded finding #{f.Number} on emission report {r.Ship.Name} (IMO {r.Ship.Imo}) {r.Period}"
            + (voyage is null ? "." : $" for {FindingView.VoyageLabel(voyage)}.")
            + (f.RequestedAction is null ? "" : $" Requested: {f.RequestedAction}")
            + (f.DueDate is { } due ? $" Due: {due:dd.MM.yyyy}." : "");
        await board.ToOrganizationAsync(r.CompanyId, MessageLevel.Warning, text[..Math.Min(text.Length, MessageBoard.MaxText)]);
    }

    public async Task<Result<FindingView>> AddAsync(Actor actor, Guid id, FindingRequest req)
    {
        if (await WriterAsync(actor, id) is { } denied) return denied;
        if (Validate(req) is { } bad) return bad;
        var number = (await db.ReportFindings.Where(f => f.ReportId == id).MaxAsync(f => (int?)f.Number) ?? 0) + 1;
        if (await CheckVoyageAsync(id, req.VoyageId) is { } badVoyage) return badVoyage;
        var f = new ReportFinding
        {
            ReportId = id, Number = number, ReportedBy = Who(actor),
            ReportedByType = actor.OrganizationType, ReportedByOrg = actor.Organization.Name,
        };
        Apply(f, req);
        db.ReportFindings.Add(f);
        await db.SaveChangesAsync();
        await NotifyAsync(actor, f);
        return FindingView.From(f, (await VoyagesOf([f])).Values.FirstOrDefault());
    }

    public async Task<Result<FindingView>> UpdateAsync(Actor actor, Guid id, Guid findingId, FindingRequest req)
    {
        if (await WriterAsync(actor, id) is { } denied) return denied;
        var f = await db.ReportFindings.FirstOrDefaultAsync(x => x.Id == findingId && x.ReportId == id);
        if (f is null) return Error.NotFound();
        if (Validate(req) is { } bad) return bad;
        if (await CheckVoyageAsync(id, req.VoyageId) is { } badVoyage) return badVoyage;
        Apply(f, req);
        f.EditedAt = DateTime.UtcNow; f.EditedBy = Who(actor);
        await db.SaveChangesAsync();
        return FindingView.From(f, (await VoyagesOf([f])).Values.FirstOrDefault());
    }

    private static string Who(Actor actor) =>
        string.IsNullOrWhiteSpace(actor.User.FullName) ? actor.User.UserName ?? "" : actor.User.FullName;

    /// <summary>Yazabilen: raporu gören şirket ya da doğrulayıcı (salt okuyucu değil).</summary>
    private async Task<Error?> WriterAsync(Actor actor, Guid id)
    {
        if (actor.IsReadOnly) return Error.Forbidden();
        if (actor.OrganizationType is not (OrganizationType.Sirket or OrganizationType.Dogrulayici)
            || !await access.Visible(db.EmissionReports, actor).AnyAsync(r => r.Id == id)) return Error.NotFound();
        return null;
    }

    private static Error? Validate(FindingRequest req)
    {
        var missing = new List<string>();
        if (req.Finding is null || !Enum.IsDefined(req.Finding.Value)) missing.Add("Finding");
        if (req.Status is null || !Enum.IsDefined(req.Status.Value)) missing.Add("Status");
        if (string.IsNullOrWhiteSpace(req.Description)) missing.Add("Description");
        if (missing.Count > 0) return Error.Invalid($"Please fill in the mandatory fields: {string.Join(", ", missing)}.");
        if ((req.RegulationReference ?? "").Length > 200 || req.Description!.Length > 4000 || (req.RequestedAction ?? "").Length > 2000)
            return Error.Invalid("One or more fields are too long.");
        return null;
    }
}
