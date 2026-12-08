using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Annual;
using MrvTr.Application.Sources;
using MrvTr.Domain;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Reports;

/// <summary>Raporun içeriğine dair hesaplar: anlık kopya ve "dayandığı veri değişti mi?" denetimi.</summary>
public sealed class ReportContent(MrvTrDbContext db)
{
    /// <summary>B1: raporun o anki tam içeriği (belge sürümü / durum geçişi anında saklanır, sonradan değişmez).</summary>
    public async Task<string> SnapshotAsync(EmissionReport r)
    {
        var ship = await db.Ships.AsNoTracking().FirstAsync(s => s.Id == r.ShipId);
        var company = await db.Organizations.AsNoTracking().Where(o => o.Id == r.CompanyId).Select(o => o.Name).FirstOrDefaultAsync();
        var equipment = await db.MeasurementEquipment.AsNoTracking()
            .Where(x => x.EmissionReportId == r.Id).OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).ToListAsync();
        var sources = await db.EmissionSources.AsNoTracking()
            .Where(x => x.EmissionReportId == r.Id).OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).ToListAsync();
        // Resmî belge: raporun dayandığı sefer / liman emisyonları ve yıllık göstergeler de sürümle birlikte saklanır
        var voyageIds = db.Voyages.Where(v => v.ShipId == r.ShipId && v.CompanyId == r.CompanyId).Select(v => v.Id);
        var records = await db.CalculationRecords.AsNoTracking()
            .Where(x => voyageIds.Contains(x.VoyageId) && x.Regime == r.Regime && x.Period == r.Period && x.IsCurrent)
            .Select(x => new { x.VoyageId, x.Total }).ToListAsync();
        var ids = records.Select(x => x.VoyageId).Distinct().ToList();
        var voyages = (await db.Voyages.AsNoTracking().Include(v => v.FuelEntries).Where(v => ids.Contains(v.Id)).ToListAsync())
            .OrderBy(v => v.DepartureDate).ThenBy(v => v.DepartureTime)
            .Select(v => new
            {
                v.DeparturePort, v.ArrivalPort, departure = v.DepartureDate, v.DepartureTime, arrival = v.ArrivalDate, v.ArrivalTime,
                category = string.Join(", ", v.FuelEntries.Select(f => f.Category).Distinct()),
                fuel = string.Join(", ", v.FuelEntries.Select(f => $"{f.FuelKey} {f.Mass?.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) ?? "?"} t")),
                v.DistanceNm, co2eq = records.Where(x => x.VoyageId == v.Id).Sum(x => x.Total),
            }).ToList();
        var annual = r.Regime == Regime.Mrv ? await db.AnnualEmissions.AsNoTracking()
            .SingleOrDefaultAsync(a => a.ShipId == r.ShipId && a.CompanyId == r.CompanyId && a.Period == r.Period) : null;
        var figures = annual is null ? null : AnnualRecords.ReportFigures(annual);
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            capturedAt = DateTime.UtcNow, status = r.Status.ToString(), r.Revision, regime = r.Regime.ToString(), r.Period, r.Total,
            r.PartialFrom, r.PartialTo,
            ship = new { ship.Imo, ship.Name, ship.Flag, ship.ShipType }, company,
            content = r.ContentJson is null ? null : System.Text.Json.Nodes.JsonNode.Parse(r.ContentJson),
            equipment = equipment.Select(x => new { x.Name, x.AppliedTo, x.TechnicalDescription }),
            sources = sources.Select(EmissionSourceItem.From),
            voyages,
            annual = figures is null ? null : new { figures.Total, figures.DistanceNm, figures.SeaHours, figures.FuelConsumption, figures.SourceVoyages },
        }, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
    }

    public async Task<string?> StaleReasonAsync(EmissionReport report) => (await StaleAsync(report)).reason;

    /// <summary>
    /// B25: raporun dayandığı veri, rapor oluşturulduktan sonra değişti mi? Değiştiyse kullanıcıya gösterilecek
    /// açıklama döner (null = güncel). Yıllık kayıttan oluşan MRV raporu: dönemde yıllık kayda girmemiş sefer/liman
    /// kaydı varsa ya da yıllık toplam rapor toplamından farklıysa bayattır. Doğrudan seferlerden oluşan rapor:
    /// hesap kayıtlarının bugünkü toplamı rapor toplamından farklıysa bayattır.
    /// </summary>
    public async Task<(string? reason, decimal? current)> StaleAsync(EmissionReport r, CancellationToken token = default)
    {
        // dönemde yakıt miktarı henüz bilinmeyen sefer / liman kaydı: hesaplanmadı, rapor eksik kalır — gönderilmez, yeniden hesaplanmaz
        if (await IncompleteVoyagesAsync(r, token) is > 0 and var incomplete)
            return ($"{incomplete} voyage or port emission record(s) of this period have fuel amounts that are not known yet. "
                + "Enter the amounts (Actions › Edit) before submitting the report.", null);
        if (r.Regime == Regime.FuelEu) return (null, null);
        var annual = r.Regime == Regime.Mrv ? await db.AnnualEmissions.AsNoTracking().SingleOrDefaultAsync(a =>
            a.ShipId == r.ShipId && a.CompanyId == r.CompanyId && a.Period == r.Period, token) : null;
        if (annual is not null)
        {
            var (from, to, _) = AnnualRecords.Range(annual);
            var included = AnnualRecords.SourceIds(annual);
            var fuelKeys = MrvTr.Domain.Emissions.EmissionCalculator.Factors.Keys.ToArray();
            var missing = await db.Voyages.AsNoTracking().AnyAsync(v => v.ShipId == r.ShipId && v.CompanyId == r.CompanyId
                && v.DepartureDate >= from && v.DepartureDate <= to && v.ArrivalDate >= from && v.ArrivalDate <= to
                && v.FuelEntries.Any(f => f.Mass > 0 && fuelKeys.Contains(f.FuelKey)) && !included.Contains(v.Id), token);
            // yıllık kayda alınmış bir sefer, kayıttan sonra düzeltildiyse
            var corrected = !missing && await db.Voyages.AsNoTracking().AnyAsync(v => included.Contains(v.Id) && v.UpdatedAt > annual.RecordedAt, token);
            if (missing || corrected)
                return ("Voyage or port emissions were added or changed after the annual emissions were saved. "
                    + "Open Annual emissions, run Automatic data filling and save, then recalculate this report.", null);
            var current = await AnnualTotalAsync(r.ShipId, r.CompanyId, r.Period, token);
            if (current is { } c && c != r.Total)
                return ($"The annual emissions changed after this report was created (report total {r.Total:0.##} t, current {c:0.##} t). Recalculate the report.", c);
            return (null, current);
        }
        var voyageIds = db.Voyages.Where(v => v.ShipId == r.ShipId && v.CompanyId == r.CompanyId).Select(v => v.Id);
        var sum = await db.CalculationRecords.Where(x => voyageIds.Contains(x.VoyageId) && x.Regime == r.Regime && x.Period == r.Period && x.IsCurrent)
            .SumAsync(x => (decimal?)x.Total, token) ?? 0m;
        return sum != r.Total
            ? ($"Voyage or port emissions changed after this report was created (report total {r.Total:0.##} t, current {sum:0.##} t). Recalculate the report.", sum)
            : (null, sum);
    }

    /// <summary>Raporun dönemindeki (kısmi raporda aralığındaki), yakıt miktarı henüz bilinmeyen sefer / liman kayıtları.</summary>
    private Task<int> IncompleteVoyagesAsync(EmissionReport r, CancellationToken token)
    {
        var voyages = db.Voyages.AsNoTracking().Where(v => v.ShipId == r.ShipId && v.CompanyId == r.CompanyId && v.FuelEntries.Any(f => f.Mass == null));
        voyages = r.PartialFrom is { } from && r.PartialTo is { } to
            ? voyages.Where(v => v.DepartureDate <= to && v.ArrivalDate >= from)
            : voyages.Where(v => v.DepartureDate.Year == r.Period || v.ArrivalDate.Year == r.Period);
        return voyages.CountAsync(token);
    }

    /// <summary>Yıllık kayıttan MRV toplamı (önceki şirketlerin aynı dönem kayıtları dahil) — oluşturma ve yeniden hesaplama ortak.</summary>
    public async Task<decimal?> AnnualTotalAsync(Guid shipId, Guid companyId, int period, CancellationToken token)
    {
        var records = await db.AnnualEmissions.AsNoTracking().Where(a => a.ShipId == shipId && a.Period == period).ToListAsync(token);
        var own = records.FirstOrDefault(a => a.CompanyId == companyId);
        if (own is null || AnnualRecords.ReportFigures(own).Total is not { } total) return null;
        total += records.Where(a => a.CompanyId != companyId).Sum(a => AnnualRecords.ReportFigures(a).Total ?? 0m);
        return decimal.Round(total, 6, MidpointRounding.AwayFromZero);
    }
}
