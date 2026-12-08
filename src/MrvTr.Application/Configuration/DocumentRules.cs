namespace MrvTr.Application.Configuration;

/// <summary>
/// Yüklenebilecek belge türleri. Tür dosya adından değil İÇERİKTEN de doğrulanır (ilk baytlar): adı ".pdf" olan bir HTML ya da
/// çalıştırılabilir dosya reddedilir. İçerik türünü sunucu belirler; tarayıcının bildirdiğine güvenilmez. HTML / SVG / betik
/// yüklenemez (tarayıcıda kod çalıştırabilirler).
/// </summary>
public static class DocumentRules
{
    public const string NotAllowedMessage = "This file type is not allowed. Allowed types: PDF, images (PNG, JPEG, GIF), Word, Excel, OpenDocument, CSV, text and XML.";
    public const string MismatchMessage = "The file content does not match its type.";

    private static readonly byte[] Pdf = "%PDF"u8.ToArray(), Png = [0x89, 0x50, 0x4E, 0x47], Jpeg = [0xFF, 0xD8, 0xFF], Gif = "GIF8"u8.ToArray(),
        Zip = [0x50, 0x4B, 0x03, 0x04], Ole = [0xD0, 0xCF, 0x11, 0xE0];

    private sealed record Kind(string ContentType, Func<byte[], bool> Matches);

    private static readonly Dictionary<string, Kind> Kinds = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = new("application/pdf", c => Starts(c, Pdf)),
        [".png"] = new("image/png", c => Starts(c, Png)),
        [".jpg"] = new("image/jpeg", c => Starts(c, Jpeg)),
        [".jpeg"] = new("image/jpeg", c => Starts(c, Jpeg)),
        [".gif"] = new("image/gif", c => Starts(c, Gif)),
        [".docx"] = new("application/vnd.openxmlformats-officedocument.wordprocessingml.document", c => Starts(c, Zip)),
        [".xlsx"] = new("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", c => Starts(c, Zip)),
        [".odt"] = new("application/vnd.oasis.opendocument.text", c => Starts(c, Zip)),
        [".ods"] = new("application/vnd.oasis.opendocument.spreadsheet", c => Starts(c, Zip)),
        [".doc"] = new("application/msword", c => Starts(c, Ole)),
        [".xls"] = new("application/vnd.ms-excel", c => Starts(c, Ole)),
        [".csv"] = new("text/csv", IsPlainText),
        [".txt"] = new("text/plain", IsPlainText),
        [".xml"] = new("application/xml", c => IsPlainText(c) && !LooksLikeHtml(c)),
    };

    public static string AcceptAttribute => string.Join(",", Kinds.Keys);

    /// <summary>Dosya kabul edilebilir mi? Kabulse sunucunun belirlediği içerik türü, değilse hata mesajı.</summary>
    public static (string? ContentType, string? Error) Check(string fileName, byte[] content)
    {
        if (!Kinds.TryGetValue(Path.GetExtension(fileName), out var kind)) return (null, NotAllowedMessage);
        return kind.Matches(content) ? (kind.ContentType, null) : (null, MismatchMessage);
    }

    private static bool Starts(byte[] c, byte[] magic) => c.Length >= magic.Length && c.AsSpan(0, magic.Length).SequenceEqual(magic);

    /// <summary>Metin dosyası: ikili veri (NUL) yok, HTML / betik değil.</summary>
    private static bool IsPlainText(byte[] c) => !c.AsSpan(0, Math.Min(c.Length, 8192)).Contains((byte)0) && !LooksLikeHtml(c);

    private static bool LooksLikeHtml(byte[] c)
    {
        var head = System.Text.Encoding.UTF8.GetString(c, 0, Math.Min(c.Length, 1024)).TrimStart('﻿', ' ', '\t', '\r', '\n').ToLowerInvariant();
        return head.StartsWith("<!doctype html") || head.StartsWith("<html") || head.Contains("<script") || head.Contains("<svg") || head.Contains("<iframe");
    }
}
