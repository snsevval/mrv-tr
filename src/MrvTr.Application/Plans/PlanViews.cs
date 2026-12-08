using System.Text.Json;
using MrvTr.Application.Sources;
using MrvTr.Domain;
using MrvTr.Domain.Monitoring;

namespace MrvTr.Application.Plans;

// İzleme planı okuma yanıtları. Alan adları arayüzün okuduğu JSON'la aynı; biçim ResponseShapeTests ile sabit (KK-012).

public sealed record PlanList(int Count, IReadOnlyList<PlanListItem> Plans);

public sealed record PlanListItem(Guid Id, string Imo, string ShipName, Regime Regime, int Version, MonitoringPlanStatus Status,
    string? Title, DateTime UpdatedAt);

/// <summary>
/// Plan ayrıntısı. <c>Sections</c>: planın bölüm içeriği (arayüzün JSON belgesi, girilmemişse null);
/// <c>AvailableTriggers</c>: plan bu durumdayken iş akışında mümkün geçişler (yetki ayrıca denetlenir).
/// </summary>
public sealed record PlanDetail(
    Guid Id, string Imo, string ShipName, Regime Regime, int Version, MonitoringPlanStatus Status, string? Title,
    DateTime CreatedAt, DateTime UpdatedAt, DateOnly CreationDate, JsonElement? Sections,
    IReadOnlyList<PlanDocumentVersion> DocumentVersions, IReadOnlyList<MeasurementEquipmentItem> Equipment,
    IReadOnlyList<EmissionSourceItem> Sources, bool CanEditEquipment, string? CompanyName, string? VerifierName,
    IReadOnlyList<string> AvailableTriggers, bool Terminal, IReadOnlyList<PlanEventView> Events);

/// <summary>Plan belgesinin bir sürümü (<c>Version</c>: "plan sürümü.belge numarası", ör. "2.03").</summary>
public sealed record PlanDocumentVersion(
    Guid Id, int Number, string Version, DateTime At, MonitoringPlanStatus Status, string? UserName, OrganizationType EntityType,
    string? EntityName, string? Observations, bool CanEdit, bool HasContent);

public sealed record PlanEventView(
    MonitoringPlanStatus From, MonitoringPlanStatus To, string Trigger, OrganizationType ActorOrgType, string? ActorOrgName,
    bool Rejected, string? Note, DateTime At, string? ActorUserName);
