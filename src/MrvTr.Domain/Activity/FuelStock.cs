namespace MrvTr.Domain.Activity;

/// <summary>
/// Tank ölçümü: belli bir anda gemide kalan yakıt miktarı (ROB, ton). Liman ziyaretinin hemen öncesindeki ve sonrasındaki iki ölçüm
/// ile aradaki ikmal, limanda tüketilen yakıtı ikinci bir yoldan hesaplamaya yarar: önceki ölçüm + ikmal − sonraki ölçüm.
/// Hesap yalnız gösterilir; şirketin beyanını (liman emisyonu kaydı) değiştirmez.
/// </summary>
public class TankSounding
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ShipId { get; set; }
    public Ship Ship { get; set; } = null!;

    /// <summary>Ölçümü kaydeden şirket (sorumluluk dönemi sahibi); başka şirket görmez.</summary>
    public Guid CompanyId { get; set; }
    public Organization Company { get; set; } = null!;

    /// <summary>Ölçüm zamanı (UTC).</summary>
    public DateTime MeasuredAt { get; set; }

    /// <summary>EmissionCalculator yakıt anahtarı (HFO, MDO, …).</summary>
    public string FuelKey { get; set; } = "";

    /// <summary>Tankta kalan yakıt (ton).</summary>
    public decimal RobTonnes { get; set; }

    /// <summary>Ölçümün kaynağı (ör. "Sounding report"); serbest metin.</summary>
    public string Source { get; set; } = "";
    public string? Reference { get; set; }
}

/// <summary>Yakıt ikmali: gemiye teslim edilen yakıt (yakıt teslim belgesi / BDN).</summary>
public class BunkerDelivery
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ShipId { get; set; }
    public Ship Ship { get; set; } = null!;

    public Guid CompanyId { get; set; }
    public Organization Company { get; set; } = null!;

    /// <summary>Teslim zamanı (UTC).</summary>
    public DateTime DeliveredAt { get; set; }

    /// <summary>Teslim limanı (UN/LOCODE).</summary>
    public string PortLocode { get; set; } = "";

    public string FuelKey { get; set; } = "";

    /// <summary>Teslim edilen miktar (ton).</summary>
    public decimal MassTonnes { get; set; }

    /// <summary>Yakıt teslim belgesi numarası.</summary>
    public string? DocumentNo { get; set; }
}
