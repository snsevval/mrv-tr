namespace MrvTr.Domain.Activity;

/// <summary>
/// Liman sözlüğü kaydı (UN/LOCODE): 5 karakterli kod (ilk iki harf ülke), adı, ülkesi, AEA üyeliği ve koordinatı. Seferin kalkış ve
/// varış limanı bu koddan seçilir; seferin kapsam kategorisi (AB içi, AB'den çıkış, AB'ye giriş, kapsam dışı) limanların AEA
/// üyeliğinden sunucuda hesaplanır (<see cref="PortScope"/>). Tohum: UN/LOCODE'un deniz limanı işlevli kayıtları (UNECE).
/// </summary>
public class Port
{
    /// <summary>UN/LOCODE (ör. NLRTM).</summary>
    public string Locode { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Aksansız ad (arama için; ör. "Iskenderun").</summary>
    public string NameAscii { get; set; } = "";
    public string CountryCode { get; set; } = "";
    public bool IsEea { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
}

/// <summary>Limanın AEA üyeliği ve iki limandan seferin kapsam kategorisi (AB MRV 2015/757 Md. 2, 3; AB ETS 2003/87 Md. 3ga).</summary>
public static class PortScope
{
    public const string EuEu = "EU–EU";
    public const string EuNonEu = "EU→non-EU";
    public const string NonEuEu = "non-EU→EU";
    public const string WithinPort = "Within port";
    public const string OutOfScope = "Out of scope";

    /// <summary>
    /// AEA ülkeleri: 27 AB üyesi + İzlanda, Liechtenstein, Norveç; UN/LOCODE'da ayrı ülke koduyla geçen Fransız en dış bölgeleri
    /// (Guadeloupe, Fransız Guyanası, Martinik, Mayotte, Réunion, Saint-Martin) AB'nin parçasıdır. Türkiye ve Birleşik Krallık değildir.
    /// </summary>
    public static readonly IReadOnlySet<string> EeaCountries = new HashSet<string>
    {
        "AT", "BE", "BG", "HR", "CY", "CZ", "DK", "EE", "FI", "FR", "DE", "GR", "HU", "IE", "IT", "LV", "LT", "LU", "MT", "NL",
        "PL", "PT", "RO", "SK", "SI", "ES", "SE", "IS", "LI", "NO", "GP", "GF", "MQ", "YT", "RE", "MF",
    };

    public static bool IsEeaCountry(string countryCode) => EeaCountries.Contains(countryCode.ToUpperInvariant());

    /// <summary>Seferin kategorisi: iki liman AEA'da → AB içi; yalnız kalkış → AB'den çıkış; yalnız varış → AB'ye giriş; hiçbiri → kapsam dışı.</summary>
    public static string Category(bool departureEea, bool arrivalEea) => (departureEea, arrivalEea) switch
    {
        (true, true) => EuEu,
        (true, false) => EuNonEu,
        (false, true) => NonEuEu,
        _ => OutOfScope,
    };
}
