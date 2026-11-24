using Microsoft.AspNetCore.Mvc;

namespace MrvTr.Api.Controllers;

/// <summary>
/// Sağlık/doğrulama uç noktası. Frontend ve izleme için API'nin ayakta olduğunu bildirir.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new
    {
        status = "ok",
        app = "MRV-TR API",
        framework = Environment.Version.ToString(),
        timeUtc = DateTime.UtcNow
    });
}
