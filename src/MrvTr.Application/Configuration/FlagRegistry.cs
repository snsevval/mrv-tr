namespace MrvTr.Application.Configuration;

/// <summary>
/// THETIS Flag State: bir ülkenin birden fazla bayrağı (sicili) olabilir; ör. France → France, French Polynesia (FR),
/// French Southern Territories (FR). Kayıtlı (self register) bayrak devleti kullanıcısı ülkesinin tüm bayraklarının
/// temsilcisi olarak onaylanır; oluşturduğu kullanıcılara bu bayraklardan bazılarını atar.
/// </summary>
public static class FlagRegistry
{
    private static readonly Dictionary<string, string[]> Flags = new(StringComparer.OrdinalIgnoreCase)
    {
        ["France"] = ["France", "French Polynesia (FR)", "French Southern Territories (FR)"],
    };

    public static string[] For(string? country) =>
        string.IsNullOrWhiteSpace(country) ? [] : Flags.TryGetValue(country.Trim(), out var f) ? f : [country.Trim()];
}
