using Microsoft.AspNetCore.Mvc;

namespace MrvTr.Api.Controllers;

/// <summary>
/// Herkese açık site bilgisi: ana sayfa, SSS ve kayıt ekranlarında gösterilen destek adresi.
/// Adres yapılandırmadan gelir (App:SupportEmail; canlıda ortam değişkeni App__SupportEmail); verilmemişse yer tutucu.
/// </summary>
[ApiController]
public class PublicInfoController(IConfiguration config) : ControllerBase
{
    public const string PlaceholderSupportEmail = "destek@mrv-tr.local";

    [HttpGet("api/public/info")]
    public IActionResult Info() => Ok(new
    {
        supportEmail = string.IsNullOrWhiteSpace(config["App:SupportEmail"]) ? PlaceholderSupportEmail : config["App:SupportEmail"]!.Trim(),
    });
}
