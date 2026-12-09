using MrvTr.Domain;

namespace MrvTr.Application.Fleet;

// Filo okuma yanıtları. Alan adları arayüzün okuduğu JSON'la aynı; biçim ResponseShapeTests ile sabit (KK-012).

/// <summary>Şirketin filosu: aktif gemiler + filodan çıkmış ama verisi görüntülenen gemiler ("In Fleet = No").</summary>
public sealed record FleetList(int Count, IReadOnlyList<FleetShip> Ships, IReadOnlyList<FleetShipSummary> FormerShips);

/// <summary>Gemi künyesi özeti. <c>Particulars</c>: arayüzün JSON metni (ShipParticulars), girilmemişse null.</summary>
public sealed record FleetShipSummary(Guid Id, string Imo, string Name, string? ShipType, string? Flag, string? Particulars);

/// <summary>Filodaki gemi: şirketin üstlendiği kapsamlar, kapsam bazında sorumlu şirketler, aktif doğrulayıcı atamaları.</summary>
public sealed record FleetShip(
    Guid Id, string Imo, string Name, string? ShipType, string? Flag, string? Particulars,
    IReadOnlyList<string> Scopes, IReadOnlyList<ScopeCompany> ScopeCompanies, IReadOnlyList<FleetAssignment> Assignments);

/// <summary>Bir kapsamı (MRV/ETS ya da FuelEU) üstlenen şirket; <c>Mine</c>: istek yapan şirket mi.</summary>
public sealed record ScopeCompany(string Scope, string Company, bool Mine, DateOnly EffectiveDate, string? Nature, CompanyDetails.Details? Details);

public sealed record FleetAssignment(Guid Id, Guid VerifierId, string VerifierName, Regime Regime, DateOnly StartDate);

/// <summary>Geminin seferleri (yeniden eskiye) ve her seferin hesap kayıtları.</summary>
public sealed record VoyageList(int Count, IReadOnlyList<VoyageView> Voyages);

public sealed record VoyageView(
    Guid Id, string DeparturePort, string ArrivalPort, DateOnly DepartureDate, DateOnly ArrivalDate,
    string? DepartureTime, string? ArrivalTime, string? PortActivity, string? PortCountry, decimal? DistanceNm, decimal? SeaHours,
    bool IceClass, IReadOnlyList<VoyageFuelView> Fuels, IReadOnlyList<VoyageRecordView> Records,
    string? DeparturePortName = null, string? ArrivalPortName = null, int DataVersion = 1, DateTime? UpdatedAt = null,
    bool Complete = true, string? VoyageNo = null);

/// <param name="Mass">Ton; null = henüz bilinmiyor (sefer hesaplanmadı), 0 = ölçülmüş sıfır.</param>
public sealed record VoyageFuelView(string FuelKey, decimal? Mass, string Category, string Machine, string? PortActivity, bool RedII = false);

/// <summary>Seferin bir rejimdeki hesap kaydı: kullanılan kural / yöntem sürümü ve girdinin SHA-256 özeti (KK-010).</summary>
public sealed record VoyageRecordView(
    Regime Regime, decimal Total, int Period, string ScopeNote, string RuleVersion, string MethodVersion, string FactorSource,
    string InputHash, DateTime ComputedAt);
