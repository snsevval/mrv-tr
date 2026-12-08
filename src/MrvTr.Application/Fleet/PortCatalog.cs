using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Common;
using MrvTr.Domain.Activity;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Fleet;

/// <summary>Liman sözlüğü kaydı (yanıt).</summary>
public sealed record PortView(string Locode, string Name, string CountryCode, string Country, bool IsEea, decimal? Latitude, decimal? Longitude);

public sealed record PortList(IReadOnlyList<PortView> Ports);

public sealed record CountryView(string Code, string Name, bool IsEea);

public sealed record CountryList(IReadOnlyList<CountryView> Countries);

/// <summary>İki limanın sözlükteki kaydı ve seferin kapsam kategorisi (sunucuda hesaplanır).</summary>
public sealed record VoyageScope(PortView Departure, PortView Arrival, string Category);

/// <summary>
/// Liman sözlüğü (UN/LOCODE): arama, tek liman, ülkeler ve seferdeki liman yazısının koda çevrilmesi. Sefer kaydı limanı buradan alır;
/// kapsam kategorisi limanların AEA üyeliğinden hesaplanır (<see cref="PortScope"/>), tarayıcının gönderdiği kategoriye bakılmaz.
/// </summary>
public sealed class PortCatalog(MrvTrDbContext db)
{
    public const int MaxResults = 30;

    /// <summary>
    /// Sözlükte yerel / İngilizce adla geçen sık limanların Türkçe ve yaygın adları (ör. "Pire" → Piraeus, "Antwerp" → Antwerpen):
    /// aramada ve yazılan limanın koda çevrilmesinde kullanılır.
    /// </summary>
    private static readonly Dictionary<string, string> Aliases = new()
    {
        ["pire"] = "GRPIR", ["selanik"] = "GRSKG", ["iskenderiye"] = "EGALY", ["marsilya"] = "FRMRS", ["cenova"] = "ITGOA", ["genoa"] = "ITGOA",
        ["venedik"] = "ITVCE", ["venice"] = "ITVCE", ["naples"] = "ITNAP", ["lizbon"] = "PTLIS", ["lisbon"] = "PTLIS",
        ["kostence"] = "ROCND", ["leymosun"] = "CYLMS", ["kopenhag"] = "DKCPH", ["copenhagen"] = "DKCPH",
        ["singapur"] = "SGSIN", ["sanghay"] = "CNSHA", ["cebelitarik"] = "GIGIB", ["hayfa"] = "ILHFA", ["beyrut"] = "LBBEY",
        ["kazablanka"] = "MACAS", ["barselona"] = "ESBCN", ["valensiya"] = "ESVLC", ["anvers"] = "BEANR", ["antwerp"] = "BEANR",
        ["gothenburg"] = "SEGOT", ["ambarli"] = "TRIST", ["haydarpasa"] = "TRIST",
    };

    private static string CountryName(string code) => PortSeed.Countries.TryGetValue(code, out var n) ? n : code;

    public static PortView View(Port p) => new(p.Locode, p.Name, p.CountryCode, CountryName(p.CountryCode), p.IsEea, p.Latitude, p.Longitude);

    /// <summary>Aksan ve büyük / küçük harf duyarsız karşılaştırma için sadeleştirme ("İzmir" → "izmir").</summary>
    public static string Plain(string text)
    {
        var lower = text.Trim().Replace('İ', 'I').Replace('ı', 'i').ToLowerInvariant();
        var decomposed = lower.Normalize(System.Text.NormalizationForm.FormD);
        return new string([.. decomposed.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)]);
    }

    /// <summary>
    /// Arama: koda (NLRTM, "NL RTM") ya da ada göre (başı eşleşenler önce); <paramref name="country"/> verilirse yalnız o ülke. En çok
    /// <see cref="MaxResults"/> kayıt.
    /// </summary>
    public async Task<PortList> SearchAsync(string? q, string? country, CancellationToken token)
    {
        var query = db.Ports.AsNoTracking();
        var cc = country?.Trim().ToUpperInvariant();
        if (cc is { Length: 2 }) query = query.Where(p => p.CountryCode == cc);
        var text = (q ?? "").Trim();
        if (text.Length > 0)
        {
            var code = text.Replace(" ", "").ToUpperInvariant();
            var plain = Plain(text);
            var pattern = "%" + plain.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            // Türkçe / yaygın ad: başı yazılana uyan takma adların limanları da
            var aliased = Aliases.Where(a => a.Key.StartsWith(plain)).Select(a => a.Value).Distinct().ToList();
            query = query.Where(p => p.Locode.StartsWith(code) || EF.Functions.ILike(p.NameAscii, pattern) || aliased.Contains(p.Locode));
            var found = await query.Take(400).ToListAsync(token);
            // önce kod ve takma ad, sonra adın başı, sonra adın içi
            var ordered = found.OrderBy(p => p.Locode.StartsWith(code) || aliased.Contains(p.Locode) ? 0 : Plain(p.NameAscii).StartsWith(plain) ? 1 : 2)
                .ThenBy(p => p.NameAscii.Length).ThenBy(p => p.NameAscii).Take(MaxResults);
            return new PortList([.. ordered.Select(View)]);
        }
        return new PortList([.. (await query.OrderBy(p => p.NameAscii).Take(MaxResults).ToListAsync(token)).Select(View)]);
    }

    public async Task<Result<PortView>> GetAsync(string locode, CancellationToken token) =>
        await db.Ports.AsNoTracking().FirstOrDefaultAsync(p => p.Locode == locode.Replace(" ", "").ToUpperInvariant(), token) is { } p
            ? View(p) : Error.NotFound("The port was not found.");

    /// <summary>Limanı olan ülkeler (ada göre).</summary>
    public async Task<CountryList> CountriesAsync(CancellationToken token)
    {
        var codes = await db.Ports.AsNoTracking().Select(p => p.CountryCode).Distinct().ToListAsync(token);
        return new CountryList([.. codes.Select(c => new CountryView(c, CountryName(c), PortScope.IsEeaCountry(c))).OrderBy(c => c.Name)]);
    }

    /// <summary>
    /// Seferdeki liman yazısını sözlükteki limana çevirir: kod ("NLRTM", "NL RTM"), "Rotterdam (NLRTM)" biçimi ya da tek bir limana ait
    /// ad ("Mersin"). Bulunamazsa ya da ad birden çok limana aitse açıklamalı hata (koddan seçilmesi istenir).
    /// </summary>
    public async Task<Result<Port>> ResolveAsync(string? text, string field, CancellationToken token, string? countryHint = null)
    {
        var raw = (text ?? "").Trim();
        if (raw.Length == 0) return Error.Invalid($"The {field} is required; choose it from the port list (UN/LOCODE).");
        var inBrackets = System.Text.RegularExpressions.Regex.Match(raw, @"\(([A-Za-z]{2}\s?[A-Za-z2-9]{3})\)\s*$");
        var code = (inBrackets.Success ? inBrackets.Groups[1].Value : raw).Replace(" ", "").ToUpperInvariant();
        if (code.Length == 5 && await db.Ports.AsNoTracking().FirstOrDefaultAsync(p => p.Locode == code, token) is { } byCode) return byCode;
        var plain = Plain(raw);
        if (Aliases.TryGetValue(plain, out var alias) && await db.Ports.AsNoTracking().FirstOrDefaultAsync(p => p.Locode == alias, token) is { } byAlias)
            return byAlias;
        var byName =(await db.Ports.AsNoTracking().Where(p => EF.Functions.ILike(p.NameAscii, plain.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")))
            .Take(10).ToListAsync(token)).Where(p => Plain(p.NameAscii) == plain).ToList();
        // aynı adlı limanlar: ülke biliniyorsa (ör. liman kalışında seçilen ülke) o ülkedeki
        if (byName.Count > 1 && countryHint?.Trim().ToUpperInvariant() is { Length: 2 } hint && byName.Count(p => p.CountryCode == hint) == 1)
            return byName.Single(p => p.CountryCode == hint);
        return byName.Count switch
        {
            1 => byName[0],
            0 => Error.Invalid($"The {field} '{raw}' is not in the port list. Choose it from the list or enter its UN/LOCODE (e.g. NLRTM)."),
            _ => Error.Invalid($"Several ports are called '{raw}' ({string.Join(", ", byName.Select(p => p.Locode))}); enter the UN/LOCODE of the {field}."),
        };
    }

    /// <summary>Seferin kategorisi (sefer formu önizlemesi; kayıtta aynı hesap yeniden yapılır).</summary>
    public async Task<Result<VoyageScope>> ScopeAsync(string? departure, string? arrival, CancellationToken token)
    {
        var dep = await ResolveAsync(departure, "departure port", token);
        if (!dep.IsSuccess) return dep.Error!;
        var arr = await ResolveAsync(arrival, "arrival port", token);
        if (!arr.IsSuccess) return arr.Error!;
        return new VoyageScope(View(dep.Value), View(arr.Value), PortScope.Category(dep.Value.IsEea, arr.Value.IsEea));
    }

    /// <summary>Kayıtlı seferdeki liman kodlarının adları (listelerde "Rotterdam (NLRTM)" göstermek için).</summary>
    public async Task<IReadOnlyDictionary<string, string>> NamesAsync(IEnumerable<string> codes, CancellationToken token)
    {
        var list = codes.Where(c => c.Length == 5).Select(c => c.ToUpperInvariant()).Distinct().ToList();
        if (list.Count == 0) return new Dictionary<string, string>();
        return await db.Ports.AsNoTracking().Where(p => list.Contains(p.Locode)).ToDictionaryAsync(p => p.Locode, p => p.Name, token);
    }
}
