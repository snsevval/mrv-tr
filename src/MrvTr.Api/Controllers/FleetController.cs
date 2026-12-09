using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MrvTr.Api.Hosting;
using MrvTr.Api.Services;
using MrvTr.Application.Annual;
using MrvTr.Application.Common;
using MrvTr.Application.Fleet;
using static MrvTr.Application.Fleet.FleetService;

namespace MrvTr.Api.Controllers;

/// <summary>
/// Filo yönetimi — yalnız ŞİRKET çalışma alanı, yalnız KENDİ gemileri (rapor Tablo 41, YG-011…020).
/// Kurallar FleetService'te; burada yalnız HTTP çevirisi.
/// </summary>
[Authorize]
[ApiController]
[Route("api/fleet")]
public class FleetController(ActorResolver actors, FleetService fleet) : ControllerBase
{
    private async Task<IActionResult> Run(Func<Actor, Task<Result<object>>> action)
    {
        var (actor, error) = await actors.ResolveAsync(User, this);
        if (error is not null) return error;
        return (await action(actor!)).ToHttp(this);
    }

    [HttpPut("ships/{imo}/nature")]
    public Task<IActionResult> SetShipNature(string imo, ShipNatureRequest req) => Run(a => fleet.SetShipNature(a, imo, req));

    [HttpPost("ships/not-found")]
    public Task<IActionResult> ReportShipsNotFound(ShipsNotFoundRequest req) => Run(a => fleet.ReportShipsNotFound(a, req));

    [HttpPut("ships/{imo}/particulars")]
    public Task<IActionResult> UpdateParticulars(string imo, ShipParticularsRequest req) => Run(a => fleet.UpdateParticulars(a, imo, req));

    [HttpGet("ships")]
    public Task<ActionResult<FleetList>> MyFleet() => this.Typed(actors, fleet.MyFleet);

    [HttpGet("verifiers")]
    public Task<IActionResult> AuthorizedVerifiers() => Run(a => fleet.AuthorizedVerifiers(a));

    [HttpPost("ships")]
    public Task<IActionResult> RegisterShip(RegisterShipRequest req) => Run(a => fleet.RegisterShip(a, req));

    [HttpGet("ships/lookup/{imo}")]
    public Task<IActionResult> LookupShip(string imo) => Run(a => fleet.LookupShip(a, imo));

    [HttpPost("ships/{imo}/wrong-company")]
    public Task<IActionResult> ReportWrongCompany(string imo, WrongCompanyRequest req) => Run(a => fleet.ReportWrongCompany(a, imo, req));

    [HttpPost("ships/{imo}/release")]
    public Task<IActionResult> ReleaseShip(string imo, [FromBody] ReleaseShipRequest? req = null) => Run(a => fleet.ReleaseShip(a, imo, req));

    [HttpPost("ships/{imo}/assign-verifier")]
    public Task<IActionResult> AssignVerifier(string imo, AssignVerifierRequest req) => Run(a => fleet.AssignVerifier(a, imo, req));

    [HttpGet("ships/{imo}/history")]
    public Task<IActionResult> ShipHistory(string imo) => Run(a => fleet.ShipHistory(a, imo));

    [HttpPost("ships/{imo}/unassign-verifier")]
    public Task<IActionResult> UnassignVerifier(string imo, RegimeRequest req) => Run(a => fleet.UnassignVerifier(a, imo, req));

    [HttpPost("ships/{imo}/voyages")]
    public Task<IActionResult> RecordVoyage(string imo, VoyageRequest req) => Run(a => fleet.RecordVoyage(a, imo, req));

    /// <summary>Seferi düzeltir: yeni veri sürümü ve yeniden hesap; önceki hesaplar güncel değil olarak kalır. Gönderilmiş rapordaki sefer kilitli.</summary>
    [HttpPut("ships/{imo}/voyages/{id:guid}")]
    public Task<IActionResult> UpdateVoyage(string imo, Guid id, VoyageRequest req) => Run(a => fleet.UpdateVoyage(a, imo, id, req));

    [HttpPost("ships/{imo}/voyages/upload")]
    public Task<IActionResult> UploadVoyages(string imo, VoyageCsvRequest req) => Run(a => fleet.UploadVoyages(a, imo, req));

    [HttpPost("ships/{imo}/port-emissions/delete")]
    public Task<IActionResult> DeletePortEmissions(string imo, DeletePortEmissionsRequest req) => Run(a => fleet.DeletePortEmissions(a, imo, req));

    [HttpPost("ships/{imo}/voyage-emissions/delete")]
    public Task<IActionResult> DeleteVoyageEmissions(string imo, DeleteVoyageEmissionsRequest req) => Run(a => fleet.DeleteVoyageEmissions(a, imo, req));

    [HttpGet("ships/{imo}/voyages")]
    public Task<ActionResult<VoyageList>> ShipVoyages(string imo) => this.Typed(actors, a => fleet.ShipVoyages(a, imo));

    /// <summary>Tank ölçümleri ve ikmaller (harita: liman ziyaretinde beyan ile tank hesabının karşılaştırması).</summary>
    [HttpGet("ships/{imo}/fuel-stock")]
    public Task<ActionResult<FuelStockView>> ShipFuelStock(string imo, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to) =>
        this.Typed(actors, a => fleet.ShipFuelStock(a, imo, from, to));

    /// <summary>Geminin sefer / liman kalışı kayıtlarına bağlı rapor bulguları (ör. doğrulayıcının talebi) — harita ve sefer paneli.</summary>
    [HttpGet("ships/{imo}/voyage-findings")]
    public Task<IActionResult> VoyageFindings(string imo, [FromServices] MrvTr.Application.Reports.ReportFindings findings) =>
        Run(async a =>
        {
            // gemi okuma kapısı: okuyamayan (başka şirket, atanmamış doğrulayıcı, raporu sunulmamış idare) boş liste değil, bulunamadı alır
            var error = await fleet.ShipReadError(a, imo);
            if (error is not null) return error;
            return await findings.ForShipAsync(a, imo);
        });

    /// <summary>Sefer taslakları (şirketin kendi sisteminden gelen, onay bekleyen sefer verisi).</summary>
    [HttpGet("voyage-drafts")]
    public Task<IActionResult> VoyageDrafts() => Run(a => fleet.VoyageDrafts(a));

    [HttpGet("voyage-drafts/{id:guid}")]
    public Task<IActionResult> VoyageDraft(Guid id) => Run(a => fleet.VoyageDraft(a, id));

    /// <summary>Bilinmeyen yakıt alanını vardiya dosyasından tamamlar.</summary>
    [HttpPost("voyage-drafts/{id:guid}/fields/{key}/from-file")]
    public Task<IActionResult> CompleteDraftField(Guid id, string key, DraftFileRequest req) => Run(a => fleet.CompleteDraftFieldFromFile(a, id, key, req));

    /// <summary>Taslağı onaylar: sefer ve liman kalışı kayıtları oluşur.</summary>
    [HttpPost("voyage-drafts/{id:guid}/approve")]
    public Task<IActionResult> ApproveVoyageDraft(Guid id) => Run(a => fleet.ApproveVoyageDraft(a, id));

    [HttpGet("ships/{imo}/annual-emissions")]
    public Task<IActionResult> ShipAnnualEmissions(string imo, CancellationToken token) => Run(a => fleet.ShipAnnualEmissions(a, imo, token));

    [HttpPost("ships/{imo}/annual-emissions/preview")]
    public Task<IActionResult> PreviewAnnualEmissions(string imo, AnnualPreviewRequest req, CancellationToken token) => Run(a => fleet.PreviewAnnualEmissions(a, imo, req, token));

    [HttpPost("ships/{imo}/annual-emissions")]
    public Task<IActionResult> SaveAnnualEmissions(string imo, AnnualSaveRequest req, CancellationToken token) => Run(a => fleet.SaveAnnualEmissions(a, imo, req, token));

    [HttpDelete("ships/{imo}/annual-emissions/{id:guid}")]
    public Task<IActionResult> DeleteAnnualEmissions(string imo, Guid id, CancellationToken token) => Run(a => fleet.DeleteAnnualEmissions(a, imo, id, token));
}
