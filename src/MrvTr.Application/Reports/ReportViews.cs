using System.Text.Json.Nodes;
using MrvTr.Application.Sources;

namespace MrvTr.Application.Reports;

// Emisyon raporu yanıtları — API SÖZLEŞMESİ. Alan adları arayüzün güvendiği adlardır (JSON'da camelCase);
// ApiContractTests bunları sabitler. Yeni alan eklenebilir; ad değiştirmek / silmek sözleşme değişikliğidir.

/// <summary>Rapor detayı (detay ekranı; oluşturma, geçiş ve yeniden hesaplama yanıtı).</summary>
public sealed record ReportDetail(
    Guid Id, string Imo, string ShipName, string Regime, string Company, string? Verifier, string? ShipType, string? Flag,
    bool CanDelete, IReadOnlyList<MeasurementEquipmentItem> Equipment, IEnumerable<EmissionSourceItem> Sources, bool CanEditEquipment,
    int Period, int Revision, string Status, decimal Total, bool Editable, string? Stale,
    DateOnly? PartialFrom, DateOnly? PartialTo, JsonNode? Content,
    int SourceVoyages, decimal? DistanceNm, decimal? SeaHours, decimal? FuelConsumption,
    DateTime CreatedAt, DateTime UpdatedAt,
    IEnumerable<string> AvailableTriggers, bool InfoRequestOpen, IEnumerable<ReportEventItem> Events,
    string? Notice = null);

/// <summary>Raporun olay günlüğü satırı (veri geçmişi).</summary>
public sealed record ReportEventItem(
    Guid Id, bool HasSnapshot, string From, string To, string Trigger, string StepCode, int RevisionAfter,
    string ActorOrgType, string? ActorOrgName, bool Rejected, string? Note, DateTime At)
{
    public static ReportEventItem Of(MrvTr.Domain.Reporting.EmissionReportEvent e) => new(
        e.Id, e.Snapshot != null, e.FromStatus.ToString(), e.ToStatus.ToString(), e.Trigger, e.StepCode, e.RevisionAfter,
        e.ActorOrgType.ToString(), e.ActorOrgName, e.Rejected, e.Note, e.At);
}

/// <summary>Rapor listesi satırı (My Fleet, rapor listeleri).</summary>
public sealed record ReportListItem(
    Guid Id, string Imo, string ShipName, string Regime, int Period, int Revision, string Status, decimal Total, DateTime UpdatedAt,
    DateOnly? PartialFrom, DateOnly? PartialTo,
    string? VrStatus, int? VrVersion, string? DocStatus, DateOnly? DocIssueDate, DateOnly? DocExpiryDate);

public sealed record ReportList(int Count, IReadOnlyList<ReportListItem> Reports);
