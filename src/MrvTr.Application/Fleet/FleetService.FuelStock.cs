using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Common;

namespace MrvTr.Application.Fleet;

/// <summary>Geminin tank ölçümü (ROB).</summary>
public sealed record TankSoundingView(DateTime MeasuredAt, string FuelKey, decimal RobTonnes, string Source, string? Reference);

/// <summary>Geminin yakıt ikmali (yakıt teslim belgesi).</summary>
public sealed record BunkerDeliveryView(DateTime DeliveredAt, string Port, string? PortName, string FuelKey, decimal MassTonnes, string? DocumentNo);

public sealed record FuelStockView(IReadOnlyList<TankSoundingView> Soundings, IReadOnlyList<BunkerDeliveryView> Bunkers);

public sealed partial class FleetService
{
    /// <summary>
    /// Geminin tank ölçümleri ve ikmalleri (harita › liman ziyareti kartı: beyan ile tank hesabının karşılaştırması). Yalnız okuma;
    /// şirket kendi gemisinin, doğrulayıcı atandığı geminin sorumlu şirket kayıtlarını görür (sefer listesiyle aynı kural).
    /// </summary>
    public async Task<Result<FuelStockView>> ShipFuelStock(Actor actor, string imo, DateOnly? from, DateOnly? to)
    {
        var (shipId, org, error) = await GetShipForReadAsync(actor, imo, CancellationToken.None);
        if (error is not null) return error;
        var start = DateTime.SpecifyKind((from ?? new DateOnly(2000, 1, 1)).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        var end = DateTime.SpecifyKind((to ?? new DateOnly(2100, 1, 1)).AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);

        var soundings = await db.TankSoundings.AsNoTracking()
            .Where(t => t.ShipId == shipId && t.CompanyId == org!.Id && t.MeasuredAt >= start && t.MeasuredAt < end)
            .OrderBy(t => t.MeasuredAt)
            .Select(t => new TankSoundingView(t.MeasuredAt, t.FuelKey, t.RobTonnes, t.Source, t.Reference)).ToListAsync();
        var bunkers = await db.BunkerDeliveries.AsNoTracking()
            .Where(b => b.ShipId == shipId && b.CompanyId == org!.Id && b.DeliveredAt >= start && b.DeliveredAt < end)
            .OrderBy(b => b.DeliveredAt).ToListAsync();
        var names = await ports.NamesAsync(bunkers.Select(b => b.PortLocode), CancellationToken.None);
        return new FuelStockView(soundings, [.. bunkers.Select(b => new BunkerDeliveryView(
            b.DeliveredAt, b.PortLocode, names.GetValueOrDefault(b.PortLocode), b.FuelKey, b.MassTonnes, b.DocumentNo))]);
    }
}
