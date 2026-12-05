namespace MrvTr.Api.Hosting;

/// <summary>
/// Sağlamlaştırma 6: canlı ortamda tehlikeli yapılandırma ya hiç açılmaz ya da açık bir uyarı yazar.
/// Geliştirme ortamında hiçbir denetim yapılmaz.
/// </summary>
public static class ProductionGuards
{
    /// <summary>Herkese açık repodaki yerel geliştirme veritabanının parolası; canlıda kullanılırsa uygulama açılmaz.</summary>
    public const string DevelopmentDbPassword = "mrvtr_dev_pw";

    public static void Check(WebApplication app)
    {
        if (app.Environment.IsDevelopment()) return;
        var config = app.Configuration;
        var log = app.Logger;

        var connection = config.GetConnectionString("Default") ?? "";
        if (connection.Contains(DevelopmentDbPassword, StringComparison.Ordinal))
            throw new InvalidOperationException(
                "The development database password is configured outside the Development environment. Set ConnectionStrings__Default with a real password.");

        // B26: e-posta bağlantılarının adresi açıkça tanımlanmalı (tanımsızsa isteğin adresi kullanılır)
        if (string.IsNullOrWhiteSpace(config["App:PublicUrl"]))
            log.LogWarning("App:PublicUrl is not configured; email links will use the request address. Set App__PublicUrl.");

        // Host başlığı denetimi: "*" her alan adına yanıt verir (Host başlığı sahteciliği, önbellek zehirleme)
        if (config["AllowedHosts"] is null or "*")
            log.LogWarning("AllowedHosts is '*'. Set AllowedHosts to the public host name (e.g. AllowedHosts=mrv.example.gov.tr).");

        var origins = config.GetSection("Cors:Origins").Get<string[]>() ?? [];
        if (origins.Any(o => o.Contains("localhost", StringComparison.OrdinalIgnoreCase)))
            log.LogWarning("Cors:Origins contains localhost outside Development: {Origins}", string.Join(", ", origins));

        if (string.IsNullOrWhiteSpace(config["Email:Smtp:Host"]))
            log.LogWarning("SMTP is not configured; activation and notification emails will not be sent.");

        // Belge deposu (KK-013): göreli yol uygulamanın çalışma klasörüne göre çözülür; konteyner yenilenince belgeler kaybolur
        if (string.Equals(config["Storage:Documents:Provider"], "FileSystem", StringComparison.OrdinalIgnoreCase)
            && !Path.IsPathFullyQualified(config["Storage:Documents:Path"] ?? ""))
            log.LogWarning("Storage:Documents:Path should be an absolute path on a persistent volume (e.g. /var/lib/mrvtr/documents).");
    }
}
