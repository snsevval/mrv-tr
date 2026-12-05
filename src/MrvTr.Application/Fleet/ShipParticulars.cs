using System.Globalization;
using System.Text.Json;
using MrvTr.Application.Common;
using MrvTr.Domain;

namespace MrvTr.Application.Fleet;

/// <summary>
/// Gemi künyesi (THETIS "Ship" penceresi: Ship Particulars + Owner) ↔ arayüzün JSON biçimi.
/// Saklama sütunlarda (KK-011); API'deki <c>particulars</c> metni eskisiyle aynı biçimde üretilir, arayüz değişmez.
/// </summary>
public static class ShipParticulars
{
    private sealed record TextField(string Section, string Key, int Max, Func<Ship, string?> Get, Action<Ship, string?> Set);
    private sealed record NumberField(string Section, string Key, int Scale, Func<Ship, decimal?> Get, Action<Ship, decimal?> Set, string Message);

    // Üst sınırlar arayüzdeki alan sınırlarıyla aynı
    private static readonly TextField[] Texts =
    [
        new("ship", "psc", 100, s => s.PscShipType, (s, v) => s.PscShipType = v),
        new("ship", "registry", 100, s => s.PortOfRegistry, (s, v) => s.PortOfRegistry = v),
        new("ship", "home", 100, s => s.HomePort, (s, v) => s.HomePort = v),
        new("ship", "classSoc", 100, s => s.ClassificationSociety, (s, v) => s.ClassificationSociety = v),
        new("ship", "ice", 50, s => s.IceClass, (s, v) => s.IceClass = v),
        new("ship", "effType", 10, s => s.TechnicalEfficiencyType, (s, v) => s.TechnicalEfficiencyType = v),
        new("ship", "other", 1000, s => s.OtherCharacteristics, (s, v) => s.OtherCharacteristics = v),
        new("owner", "number", 20, s => s.OwnerNumber, (s, v) => s.OwnerNumber = v),
        new("owner", "name", 200, s => s.OwnerName, (s, v) => s.OwnerName = v),
        new("owner", "tax", 40, s => s.OwnerTaxNumber, (s, v) => s.OwnerTaxNumber = v),
        new("owner", "contact", 100, s => s.OwnerContactPerson, (s, v) => s.OwnerContactPerson = v),
        new("owner", "email", 100, s => s.OwnerEmail, (s, v) => s.OwnerEmail = v),
        new("owner", "phone", 40, s => s.OwnerPhone, (s, v) => s.OwnerPhone = v),
        new("owner", "address", 200, s => s.OwnerAddress, (s, v) => s.OwnerAddress = v),
        new("owner", "city", 100, s => s.OwnerCity, (s, v) => s.OwnerCity = v),
        new("owner", "country", 100, s => s.OwnerCountry, (s, v) => s.OwnerCountry = v),
        new("owner", "ppb", 100, s => s.OwnerPrincipalPlaceOfBusiness, (s, v) => s.OwnerPrincipalPlaceOfBusiness = v),
    ];

    /// <summary>Sayısal alanların üst sınırı (en büyük gemiler ~ 600 000 DWT).</summary>
    public const decimal MaxNumber = 10_000_000m;

    private static readonly NumberField[] Numbers =
    [
        new("ship", "gt", 2, s => s.GrossTonnage, (s, v) => s.GrossTonnage = v, "Gross tonnage must be a number of 0 or more."),
        new("ship", "dwt", 2, s => s.Deadweight, (s, v) => s.Deadweight = v, "Deadweight must be a number of 0 or more."),
        new("ship", "effValue", 4, s => s.TechnicalEfficiencyValue, (s, v) => s.TechnicalEfficiencyValue = v,
            "Technical efficiency value must be a number of 0 or more."),
    ];

    public static readonly string[] EfficiencyTypes = ["EIV", "EEDI", "EEXI"];

    /// <summary>Gelen künyeyi doğrular ve gemiye yazar. Hata varsa gemi değişmez.</summary>
    public static Error? Apply(Ship ship, JsonElement? json)
    {
        string? Raw(string section, string key) =>
            json is { ValueKind: JsonValueKind.Object } root && root.TryGetProperty(section, out var obj) && obj.ValueKind == JsonValueKind.Object
            && obj.TryGetProperty(key, out var v)
                ? v.ValueKind switch { JsonValueKind.String => v.GetString(), JsonValueKind.Number => v.GetRawText(), _ => null }
                : null;
        static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

        var texts = Texts.Select(f => (Field: f, Value: Clean(Raw(f.Section, f.Key)))).ToList();
        if (texts.Any(t => t.Value is { } v && v.Length > t.Field.Max)) return Error.BadRequest("One or more fields are too long.");
        var effType = texts.Single(t => t.Field.Key == "effType").Value;
        if (effType is not null && !EfficiencyTypes.Contains(effType))
            return Error.BadRequest("Technical efficiency type must be EIV, EEDI or EEXI.");

        var numbers = new List<(NumberField Field, decimal? Value)>();
        foreach (var f in Numbers)
        {
            var raw = Clean(Raw(f.Section, f.Key));
            if (raw is null) { numbers.Add((f, null)); continue; }
            if (!decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) || n < 0 || n > MaxNumber)
                return Error.BadRequest(f.Message);
            numbers.Add((f, Math.Round(n, f.Scale)));
        }

        foreach (var (f, v) in texts) f.Set(ship, v);
        foreach (var (f, v) in numbers) f.Set(ship, v);
        return null;
    }

    /// <summary>
    /// Arayüzün beklediği JSON metni (<c>{ ship: {…}, owner: {…} }</c>, değerler metin). Künye hiç girilmemişse null
    /// (arayüz o zaman yalnız ad / tip / bayrakla gösterir).
    /// </summary>
    public static string? ToJson(Ship s)
    {
        if (Texts.All(f => f.Get(s) is null) && Numbers.All(f => f.Get(s) is null)) return null;
        string Num(decimal? v) => v?.ToString("0.####", CultureInfo.InvariantCulture) ?? "";
        var ship = new Dictionary<string, string>
        {
            ["imo"] = s.Imo, ["name"] = s.Name, ["flag"] = s.Flag ?? "", ["type"] = s.ShipType ?? "",
        };
        var owner = new Dictionary<string, string>();
        foreach (var f in Texts) (f.Section == "ship" ? ship : owner)[f.Key] = f.Get(s) ?? "";
        foreach (var f in Numbers) ship[f.Key] = Num(f.Get(s));
        ship["eff"] = s.TechnicalEfficiencyType is { } t && s.TechnicalEfficiencyValue is { } ev
            ? $"{t} ({Num(ev)} gCO₂/t·nm)" : "";
        return JsonSerializer.Serialize(new { ship, owner });
    }
}
