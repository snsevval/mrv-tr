using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Common;
using MrvTr.Domain;
using MrvTr.Domain.Activity;

namespace MrvTr.Application.Fleet;

public sealed record VoyageDraftFieldView(string Key, string? Value, string Source, string? SourceDetail, string Status);

/// <param name="ApproveBlock">Onay neden yapılamıyor (null = bu kullanıcı onaylayabilir).</param>
public sealed record VoyageDraftView(
    Guid Id, string Imo, string ShipName, string VoyageNo, string Connection, bool Simulated, DateTime ReceivedAt, string Status,
    string? PreparedBy, string? ApprovedBy, DateTime? ApprovedAt, bool Ready, string? ApproveBlock,
    IReadOnlyList<VoyageDraftFieldView> Fields, IReadOnlyDictionary<string, string> PortNames);

public sealed partial class FleetService
{
    /// <summary>Taslağın alan sırası (ekranda bu sırayla gösterilir).</summary>
    public static readonly string[] DraftFieldOrder =
        ["departurePort", "departureAt", "arrivalPort", "arrivalAt", "portDepartureAt", "distanceNm", "seaFuel", "berthFuel"];

    public record DraftFileRequest(string FileName, string Content);

    private const string DraftTimeFormat = "yyyy-MM-ddTHH:mm";

    private static (Organization? org, Error? error) DraftReader(Actor actor) =>
        actor.Organization.Type == OrganizationType.Sirket ? (actor.Organization, null) : (null, Error.Forbidden());

    private IQueryable<VoyageDraft> DraftsOf(Guid companyId) =>
        db.VoyageDrafts.Include(d => d.Ship).Include(d => d.Fields).Where(d => d.CompanyId == companyId);

    /// <summary>Taslak neden onaylanamıyor; null = bu kullanıcı onaylayabilir.</summary>
    private static string? ApproveBlock(Actor actor, VoyageDraft d) =>
        d.Status != VoyageDraftStatus.Taslak ? "This draft has already been approved."
        : !d.IsReady() ? "Fields marked Unknown must be completed before the voyage can be approved."
        : !actor.CanApprove ? Actor.ApproverRequiredMessage
        : d.PreparedByUserId == actor.UserId ? "You completed this draft. Another approver of your organisation must approve the voyage."
        : null;

    private async Task<VoyageDraftView> DraftView(Actor actor, VoyageDraft d)
    {
        var codes = d.Fields.Where(f => f.Key is "departurePort" or "arrivalPort" && f.Value is not null).Select(f => f.Value!);
        var names = await ports.NamesAsync(codes, CancellationToken.None);
        var fields = d.Fields.OrderBy(f => Array.IndexOf(DraftFieldOrder, f.Key)).ThenBy(f => f.LineNo)
            .Select(f => new VoyageDraftFieldView(f.Key, f.Value, f.Source, f.SourceDetail, f.Status)).ToList();
        return new VoyageDraftView(d.Id, d.Ship.Imo, d.Ship.Name, d.VoyageNo, d.Connection, d.Simulated, d.ReceivedAt, d.Status.ToString(),
            d.PreparedByName, d.ApprovedByName, d.ApprovedAt, d.IsReady(), ApproveBlock(actor, d), fields, names);
    }

    /// <summary>Şirketin sefer taslakları (yeniden eskiye).</summary>
    public async Task<Result<object>> VoyageDrafts(Actor actor)
    {
        var (org, error) = DraftReader(actor);
        if (error is not null) return error;
        var drafts = await DraftsOf(org!.Id).OrderByDescending(d => d.ReceivedAt).ToListAsync();
        var views = new List<VoyageDraftView>(drafts.Count);
        foreach (var d in drafts) views.Add(await DraftView(actor, d));
        return Ok(new { count = views.Count, drafts = views });
    }

    public async Task<Result<object>> VoyageDraft(Actor actor, Guid id)
    {
        var (org, error) = DraftReader(actor);
        if (error is not null) return error;
        var d = await DraftsOf(org!.Id).FirstOrDefaultAsync(x => x.Id == id);
        return d is null ? Error.NotFound("The voyage draft could not be found.") : Ok(await DraftView(actor, d));
    }

    /// <summary>Vardiya (tüketim) dosyasının bir satırı.</summary>
    private sealed record ShiftRow(int Line, DateTime From, DateTime To, bool AtBerth, string FuelKey, decimal Tonnes);

    /// <summary>
    /// Vardiya dosyası (noktalı virgülle ayrılmış, başlık satırlı): Tarih; Başlangıç; Bitiş; Konum; Yakıt; Tüketim (t).
    /// Satır numarası dosyadaki satır numarasıdır (başlık 1. satır). Konum: "Denizde"/"At sea" ya da "Rıhtımda"/"At berth".
    /// </summary>
    private static Result<List<ShiftRow>> ParseShiftFile(string content)
    {
        var rows = new List<ShiftRow>();
        var lines = content.Replace("\r\n", "\n").Split('\n');
        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0) continue;
            var c = line.Split(';').Select(x => x.Trim()).ToArray();
            if (c.Length < 6) return Error.Invalid($"Row {i + 1}: expected 6 columns (date; from; to; location; fuel; consumption).");
            if (!TryCsvDate(c[0], out var day)) return Error.Invalid($"Row {i + 1}: '{c[0]}' is not a valid date.");
            if (!TryShiftTime(c[1], out var from) || !TryShiftTime(c[2], out var to))
                return Error.Invalid($"Row {i + 1}: times must be written as HH:mm.");
            var place = c[3].ToLowerInvariant();
            bool atBerth;
            if (place is "rıhtımda" or "rihtimda" or "at berth") atBerth = true;
            else if (place is "denizde" or "at sea") atBerth = false;
            else return Error.Invalid($"Row {i + 1}: location must be 'Denizde' or 'Rıhtımda'.");
            var fuel = c[4].ToUpperInvariant() is "MGO" or "MDO" or "MDO/MGO" ? "MDO" : c[4].ToUpperInvariant();
            if (!TryCsvNumber(c[5], out var tonnes, out var numberError)) return Error.Invalid($"Row {i + 1}: {numberError}.");
            var start = DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            rows.Add(new ShiftRow(i + 1, start + from, start + (to <= from ? to + TimeSpan.FromDays(1) : to), atBerth, fuel, tonnes));
        }
        return rows;
    }

    private static bool TryShiftTime(string text, out TimeSpan time)
    {
        if (text.Trim() == "24:00") { time = TimeSpan.FromDays(1); return true; }
        var ok = TimeOnly.TryParseExact(text.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t);
        time = ok ? t.ToTimeSpan() : TimeSpan.Zero;
        return ok;
    }

    private static DateTime? DraftTime(VoyageDraft d, string key) =>
        d.Fields.FirstOrDefault(f => f.Key == key)?.Value is { } v
        && DateTime.TryParseExact(v, DraftTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t)
            ? DateTime.SpecifyKind(t, DateTimeKind.Utc) : null;

    /// <summary>
    /// Bilinmeyen yakıt alanını vardiya dosyasından tamamlar: rıhtım yakıtı = varış ile limandan kalkış arasındaki rıhtım satırları,
    /// seyir yakıtı = kalkış ile varış arasındaki deniz satırları. Kullanılan satırlar alanın kaynağına yazılır.
    /// Alanı tamamlayan kullanıcı taslağı hazırlayan sayılır ve taslağı kendisi onaylayamaz.
    /// </summary>
    public async Task<Result<object>> CompleteDraftFieldFromFile(Actor actor, Guid id, string key, DraftFileRequest req)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;
        var d = await DraftsOf(org!.Id).FirstOrDefaultAsync(x => x.Id == id);
        if (d is null) return Error.NotFound("The voyage draft could not be found.");
        if (d.Status != VoyageDraftStatus.Taslak) return Error.Conflict("This draft has already been approved.");
        var field = d.Fields.FirstOrDefault(f => f.Key == key);
        if (field is null || key is not ("berthFuel" or "seaFuel"))
            return Error.Invalid("Only the fuel fields can be completed from a shift file.");
        if (string.IsNullOrWhiteSpace(req.Content)) return Error.Invalid("The file is empty.");

        var parsed = ParseShiftFile(req.Content);
        if (!parsed.IsSuccess) return parsed.Error!;
        var berth = key == "berthFuel";
        var (from, to) = berth ? (DraftTime(d, "arrivalAt"), DraftTime(d, "portDepartureAt")) : (DraftTime(d, "departureAt"), DraftTime(d, "arrivalAt"));
        if (from is null || to is null) return Error.Invalid("The time window of this field is not known yet.");
        var fuelKey = berth ? "MDO" : "HFO";
        var used = parsed.Value.Where(r => r.AtBerth == berth && r.FuelKey == fuelKey && r.From >= from && r.To <= to).ToList();
        if (used.Count == 0)
            return Error.Invalid($"The file has no {(berth ? "at-berth MGO" : "at-sea HFO")} rows between {from:dd.MM.yyyy HH:mm} and {to:dd.MM.yyyy HH:mm} (UTC).");

        var fileName = Path.GetFileName(req.FileName ?? "").Trim();
        if (fileName.Length > 120) fileName = fileName[..120];
        field.Value = used.Sum(r => r.Tonnes).ToString("0.0###", CultureInfo.InvariantCulture);
        field.Source = "file";
        field.SourceDetail = $"{(fileName.Length > 0 ? fileName : "file")} · {string.Join("+", used.Select(r => r.Line))}";
        field.Status = "file";
        d.PreparedByUserId = actor.UserId;
        d.PreparedByName = actor.User.FullName ?? actor.User.UserName;
        await db.SaveChangesAsync();
        return Ok(await DraftView(actor, d));
    }

    /// <summary>
    /// Taslağı onaylar: ortak sefer kaydı (kalkış → varış, seyir yakıtı) ve varış limanındaki liman kalışı (rıhtım yakıtı) oluşur ve
    /// hesaplanır. Yalnız onaylayıcı ya da kurum yöneticisi; taslağı tamamlayan kişi onaylayamaz; bilinmeyen alan varken onaylanamaz.
    /// </summary>
    public async Task<Result<object>> ApproveVoyageDraft(Actor actor, Guid id)
    {
        var (org, error) = Company(actor);
        if (error is not null) return error;
        var d = await DraftsOf(org!.Id).FirstOrDefaultAsync(x => x.Id == id);
        if (d is null) return Error.NotFound("The voyage draft could not be found.");
        if (ApproveBlock(actor, d) is { } block)
            return d.Status != VoyageDraftStatus.Taslak || !d.IsReady() ? Error.Conflict(block) : Error.Forbidden(block);

        string V(string k) => d.Fields.First(f => f.Key == k).Value!;
        decimal N(string k) => decimal.Parse(V(k), NumberStyles.Number, CultureInfo.InvariantCulture);
        var dep = DraftTime(d, "departureAt")!.Value;
        var arr = DraftTime(d, "arrivalAt")!.Value;
        var portDep = DraftTime(d, "portDepartureAt")!.Value;
        var imo = d.Ship.Imo;

        await using var transaction = await db.Database.BeginTransactionAsync();
        var leg = await RecordVoyage(actor, imo, new VoyageRequest(
            V("departurePort"), V("arrivalPort"), DateOnly.FromDateTime(dep), DateOnly.FromDateTime(arr),
            N("distanceNm"), Math.Round((decimal)(arr - dep).TotalHours, 1), [new FuelEntryRequest("HFO", N("seaFuel"), null, null, false)], 0, false,
            DepartureTime: dep.ToString("HH:mm"), ArrivalTime: arr.ToString("HH:mm"), VoyageNo: d.VoyageNo));
        if (!leg.IsSuccess) return leg.Error!;
        var stay = await RecordVoyage(actor, imo, new VoyageRequest(
            V("arrivalPort"), V("arrivalPort"), DateOnly.FromDateTime(portDep), DateOnly.FromDateTime(arr),
            null, null, [new FuelEntryRequest("MDO", N("berthFuel"), null, InPortCategory, false, "At berth")], 0, false,
            DepartureTime: portDep.ToString("HH:mm"), ArrivalTime: arr.ToString("HH:mm"), PortActivity: "At berth", PortStay: true, VoyageNo: d.VoyageNo));
        if (!stay.IsSuccess) return stay.Error!;

        var created = await db.Voyages.Where(v => v.ShipId == d.ShipId && v.CompanyId == org.Id && v.VoyageNo == d.VoyageNo)
            .Select(v => new { v.Id, v.DeparturePort, v.ArrivalPort }).ToListAsync();
        d.VoyageId = created.FirstOrDefault(v => v.DeparturePort != v.ArrivalPort)?.Id;
        d.PortStayId = created.FirstOrDefault(v => v.DeparturePort == v.ArrivalPort)?.Id;
        d.Status = VoyageDraftStatus.Onaylandi;
        d.ApprovedByUserId = actor.UserId;
        d.ApprovedByName = actor.User.FullName ?? actor.User.UserName;
        d.ApprovedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(await DraftView(actor, d));
    }
}
