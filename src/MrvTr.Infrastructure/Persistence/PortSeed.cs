using System.Globalization;
using System.IO.Compression;
using Microsoft.EntityFrameworkCore;
using MrvTr.Domain.Activity;
using Npgsql;
using NpgsqlTypes;

namespace MrvTr.Infrastructure.Persistence;

/// <summary>
/// Liman sözlüğünün tohumu: UN/LOCODE'un deniz limanı işlevli (Function 1) kayıtları — kaynak UNECE UN/LOCODE (açık veri,
/// datahub.io/core/un-locode, 2026-12 indirildi). Uygulama içine gömülü (Persistence/Seed/ports.tsv.gz: kod, ad, aksansız ad,
/// enlem, boylam). Tablo boşsa ilk açılışta tek seferde yüklenir (PostgreSQL COPY; ~17.500 kayıt). Ülke adları ayrı dosyada.
/// </summary>
public static class PortSeed
{
    private static Stream Resource(string name) =>
        typeof(PortSeed).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"Seed resource {name} is missing.");

    private static readonly Lazy<IReadOnlyDictionary<string, string>> CountryNames = new(() =>
    {
        using var reader = new StreamReader(Resource("MrvTr.Seed.countries.tsv"));
        var names = new Dictionary<string, string>();
        while (reader.ReadLine() is { } line)
            if (line.Split('\t') is [var code, var name]) names[code] = name;
        return names;
    });

    /// <summary>Ülke kodu → İngilizce adı (UN/LOCODE ülke listesi; "Türkiye").</summary>
    public static IReadOnlyDictionary<string, string> Countries => CountryNames.Value;

    /// <summary>Gömülü listedeki limanlar.</summary>
    public static IEnumerable<Port> Read()
    {
        using var gz = new GZipStream(Resource("MrvTr.Seed.ports.tsv.gz"), CompressionMode.Decompress);
        using var reader = new StreamReader(gz);
        while (reader.ReadLine() is { } line)
        {
            var f = line.Split('\t');
            if (f.Length < 5 || f[0].Length != 5) continue;
            static decimal? Coord(string v) => decimal.TryParse(v, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;
            var country = f[0][..2];
            yield return new Port
            {
                Locode = f[0], Name = f[1], NameAscii = f[2].Length > 0 ? f[2] : f[1], CountryCode = country,
                IsEea = PortScope.IsEeaCountry(country), Latitude = Coord(f[3]), Longitude = Coord(f[4]),
            };
        }
    }

    /// <summary>Liman tablosu boşsa doldurur (başka bir örnek aynı anda doldurduysa sessizce geçer).</summary>
    public static async Task SeedAsync(MrvTrDbContext db, CancellationToken token = default)
    {
        if (await db.Ports.AnyAsync(token)) return;
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var opened = connection.State != System.Data.ConnectionState.Open;
        if (opened) await connection.OpenAsync(token);
        try
        {
            await using var import = await connection.BeginBinaryImportAsync(
                "COPY \"Ports\" (\"Locode\", \"Name\", \"NameAscii\", \"CountryCode\", \"IsEea\", \"Latitude\", \"Longitude\") FROM STDIN (FORMAT BINARY)", token);
            foreach (var p in Read())
            {
                await import.StartRowAsync(token);
                await import.WriteAsync(p.Locode, NpgsqlDbType.Varchar, token);
                await import.WriteAsync(p.Name, NpgsqlDbType.Varchar, token);
                await import.WriteAsync(p.NameAscii, NpgsqlDbType.Varchar, token);
                await import.WriteAsync(p.CountryCode, NpgsqlDbType.Varchar, token);
                await import.WriteAsync(p.IsEea, NpgsqlDbType.Boolean, token);
                if (p.Latitude is { } lat) await import.WriteAsync(lat, NpgsqlDbType.Numeric, token); else await import.WriteNullAsync(token);
                if (p.Longitude is { } lon) await import.WriteAsync(lon, NpgsqlDbType.Numeric, token); else await import.WriteNullAsync(token);
            }
            await import.CompleteAsync(token);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // başka bir uygulama örneği aynı anda doldurdu
        }
        finally
        {
            if (opened) await connection.CloseAsync();
        }
    }
}
