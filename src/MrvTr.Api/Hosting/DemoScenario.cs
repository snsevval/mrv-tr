using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MrvTr.Application.Common;
using MrvTr.Application.Fleet;
using MrvTr.Application.Reports;
using MrvTr.Domain;
using MrvTr.Domain.Activity;
using MrvTr.Domain.Reporting;
using MrvTr.Infrastructure.Identity;
using MrvTr.Infrastructure.Persistence;
using static MrvTr.Application.Fleet.FleetService;

namespace MrvTr.Api.Hosting;

/// <summary>
/// Sunum senaryosu (yalnız Demo:Scenario=true ve Production dışı): Mart 2026'da Rotterdam'a dört liman ziyareti, TURKON EGYPT'in
/// 21 Mart ziyaretinde tank ölçümleri ve ikmal (40 + 20 − 49 = 11 t; beyan 9 t), şirket sisteminden gelmiş V024 sefer taslağı
/// (rıhtım MGO bilinmiyor) ve taslağı tamamlayan / onaylayan iki şirket kullanıcısı. Testler bu senaryoyu çalıştırmaz.
/// Ayrıca doğrulayıcı uyarısı: ROZA A'nın 2026 MRV raporu doğrulamada ve doğrulayıcı, V031 Rotterdam liman kalışına bağlı açık bir
/// bulgu kaydetmiş (tank ölçümü / yakıt teslim belgesi isteniyor).
/// Her parça bir kez çalışır (sefer taslağı ya da rapor varsa atlanır). Değerler kurgusaldır.
/// </summary>
public static class DemoScenario
{
    private static DateTime Utc(int month, int day, int hour, int minute = 0) => new(2026, month, day, hour, minute, 0, DateTimeKind.Utc);

    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<MrvTrDbContext>();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var fleet = services.GetRequiredService<FleetService>();

        var company = await db.Organizations.FirstOrDefaultAsync(o => o.Name == "Örnek Denizcilik A.Ş.");
        var other = await db.Organizations.FirstOrDefaultAsync(o => o.Name == "Diğer Denizcilik A.Ş.");
        if (company is null || other is null) return;
        if (!await db.VoyageDrafts.AnyAsync(d => d.CompanyId == company.Id))
            await SeedVoyagesAsync(db, users, fleet, company, other);
        await SeedVerifierFindingAsync(services, db, users, company);
    }

    private static async Task SeedVoyagesAsync(MrvTrDbContext db, UserManager<ApplicationUser> users, FleetService fleet,
        Organization company, Organization other)
    {

        await EnsureUser(users, "hazirlayici", "hazirlayici@mrv.local", "Sefer Hazırlayıcısı", company, OrgRole.Hazirlayici);
        await EnsureUser(users, "onaylayici", "onaylayici@mrv.local", "Sefer Onaylayıcısı", company, OrgRole.Onaylayici);
        var actor = new Actor((await users.FindByNameAsync("sirket"))!, company);
        var otherActor = new Actor((await users.FindByNameAsync("digersirket"))!, other);

        var ships = await db.Ships.ToDictionaryAsync(s => s.Name);
        var turkon = ships["TURKON EGYPT"]; var roza = ships["ROZA A"]; var allegri = ships["ALLEGRI"]; var daniel = ships["DANIEL A"];

        // --- TURKON EGYPT: V024 (Santos → Rotterdam) taslakta; Rotterdam'dan sonrası kayıtlı ---
        await Leg(fleet, actor, turkon, "V025", "NLRTM", "DEHAM", Utc(3, 21, 18), Utc(3, 22, 9), 285, 38.6m);
        await Stay(fleet, actor, turkon, "V025", "DEHAM", Utc(3, 22, 9), Utc(3, 23, 15), 3.0m);
        await Leg(fleet, actor, turkon, "V026", "DEHAM", "GBFXT", Utc(3, 23, 15), Utc(3, 24, 20), 370, 44.1m);
        await Leg(fleet, actor, turkon, "V027", "GBFXT", "NLRTM", Utc(3, 27, 12), Utc(3, 28, 4), 120, 15.8m);
        await Stay(fleet, actor, turkon, "V027", "NLRTM", Utc(3, 28, 4), Utc(3, 28, 16), 5.0m);
        await Leg(fleet, actor, turkon, "V028", "NLRTM", "ESALG", Utc(3, 28, 16), Utc(4, 1, 10), 1390, 152.4m);

        // --- ROZA A ve ALLEGRI: Rotterdam'a birer ziyaret (tank ölçümü kaydı yok) ---
        await Leg(fleet, actor, roza, "V031", "GBFXT", "NLRTM", Utc(3, 9, 12), Utc(3, 10, 9, 30), 120, 16.2m);
        await Stay(fleet, actor, roza, "V031", "NLRTM", Utc(3, 10, 9, 30), Utc(3, 11, 2), 6.2m);
        await Leg(fleet, actor, roza, "V032", "NLRTM", "BEANR", Utc(3, 11, 2), Utc(3, 11, 14), 110, 12.9m);
        await Leg(fleet, actor, allegri, "A114", "ESALG", "NLRTM", Utc(3, 12, 6), Utc(3, 16, 14), 1390, 149.7m);
        await Stay(fleet, actor, allegri, "A114", "NLRTM", Utc(3, 16, 14), Utc(3, 17, 5), 7.4m);
        await Leg(fleet, actor, allegri, "A115", "NLRTM", "DEHAM", Utc(3, 17, 5), Utc(3, 17, 22), 285, 37.2m);

        // --- Diğer şirket: Rotterdam'da bir ziyaret (Örnek Denizcilik hiçbir yerde görmez) ---
        await Leg(fleet, otherActor, daniel, "D201", "BEANR", "NLRTM", Utc(3, 23, 20), Utc(3, 24, 8), 110, 13.1m);
        await Leg(fleet, otherActor, daniel, "D202", "NLRTM", "BEANR", Utc(3, 24, 20), Utc(3, 25, 7), 110, 12.8m);

        // --- TURKON EGYPT tank ölçümleri (MGO) ve ikmal: 21 Mart 40 + 20 − 49 = 11 t; 28 Mart 46 − 41 = 5 t ---
        db.TankSoundings.AddRange(
            Sounding(turkon, company, Utc(3, 21, 5, 30), 40.0m, "SR-0321-01"),
            Sounding(turkon, company, Utc(3, 21, 20), 49.0m, "SR-0321-02"),
            Sounding(turkon, company, Utc(3, 28, 3, 30), 46.0m, "SR-0328-01"),
            Sounding(turkon, company, Utc(3, 28, 17), 41.0m, "SR-0328-02"));
        db.BunkerDeliveries.Add(new BunkerDelivery
        {
            ShipId = turkon.Id, CompanyId = company.Id, DeliveredAt = Utc(3, 21, 11), PortLocode = "NLRTM", FuelKey = "MDO",
            MassTonnes = 20.0m, DocumentNo = "BDN-NLRTM-260321",
        });

        // --- V024 sefer taslağı: şirket sisteminden (simülasyon), rıhtım MGO bilinmiyor ---
        db.VoyageDrafts.Add(new VoyageDraft
        {
            ShipId = turkon.Id, CompanyId = company.Id, VoyageNo = "V024", Connection = "Company system", Simulated = true,
            ReceivedAt = Utc(3, 21, 19, 10),
            Fields =
            [
                Field("departurePort", "BRSSZ"), Field("departureAt", "2026-03-05T22:00"),
                Field("arrivalPort", "NLRTM"), Field("arrivalAt", "2026-03-21T06:00"), Field("portDepartureAt", "2026-03-21T18:00"),
                Field("distanceNm", "5420"), Field("seaFuel", "386.5"), Field("berthFuel", null),
            ],
        });
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// ROZA A 2026 MRV raporu: şirket oluşturur ve doğrulayıcıya gönderir, doğrulayıcı doğrulamaya başlar ve V031 Rotterdam liman
    /// kalışına bağlı açık bir bulgu kaydeder (şirkete mesaj panosundan bildirilir). Rapor zaten varsa hiçbir şey yapmaz.
    /// </summary>
    private static async Task SeedVerifierFindingAsync(IServiceProvider services, MrvTrDbContext db, UserManager<ApplicationUser> users,
        Organization company)
    {
        var roza = await db.Ships.FirstOrDefaultAsync(s => s.Name == "ROZA A");
        var verifierUser = await users.FindByNameAsync("dogrulayici");
        if (roza is null || verifierUser is null) return;
        if (await db.EmissionReports.AnyAsync(r => r.ShipId == roza.Id && r.Regime == Regime.Mrv && r.Period == 2026)) return;
        var stay = await db.Voyages.FirstOrDefaultAsync(v => v.ShipId == roza.Id && v.VoyageNo == "V031" && v.DeparturePort == v.ArrivalPort);
        var verifierOrg = await db.Organizations.FirstAsync(o => o.Id == verifierUser.OrganizationId);
        if (stay is null) return;

        var actor = new Actor((await users.FindByNameAsync("sirket"))!, company);
        var verifier = new Actor(verifierUser, verifierOrg);
        var created = await services.GetRequiredService<ReportCommands>().CreateAsync(actor, new CreateReportCommand(roza.Imo, Regime.Mrv, 2026), CancellationToken.None);
        if (!created.IsSuccess) throw new InvalidOperationException($"Demo report: {created.Error}");
        var id = created.Value.Report.Id;
        var transitions = services.GetRequiredService<ReportTransitionService>();
        foreach (var (who, trigger) in new[] { (actor, ErTrigger.Gonder), (verifier, ErTrigger.DogrulamayaBasla) })
        {
            var moved = await transitions.TransitionAsync(who, id, trigger, null);
            if (!moved.IsSuccess) throw new InvalidOperationException($"Demo report {trigger}: {moved.Error}");
        }
        var finding = await services.GetRequiredService<ReportFindings>().AddAsync(verifier, id, new FindingRequest(
            FindingType.NonConformity, "MRV Tüzüğü (AB) 2015/757, Md. 9 ve Ek I", FindingStatus.Open,
            "Rotterdam (NLRTM) liman kalışı, 10.03.2026 09:30 – 11.03.2026 02:00: rıhtımda geçen süre için 6,2 t MGO beyan edilmiş; "
                + "ancak bu ziyaret için varıştan önce ve kalkıştan sonra tank ölçümü ya da yakıt teslim belgesi kayıtlı değil. "
                + "Beyan edilen miktar bir ölçüme dayandırılamıyor.",
            stay.Id,
            "10.03 ve 11.03.2026 tarihli tank ölçüm raporlarını ve rıhtımda geçen süreye ait makine dairesi vardiya kaydını yükleyin "
                + "ya da 6,2 t'nin nasıl belirlendiğini açıklayın.",
            new DateOnly(2026, 12, 18)));
        if (!finding.IsSuccess) throw new InvalidOperationException($"Demo finding: {finding.Error}");
    }

    private static VoyageDraftField Field(string key, string? value) => new()
    {
        Key = key, LineNo = Array.IndexOf(DraftFieldOrder, key) + 1, Value = value, Source = "system", Status = value is null ? "unknown" : "auto",
    };

    private static TankSounding Sounding(Ship ship, Organization company, DateTime at, decimal rob, string reference) => new()
    {
        ShipId = ship.Id, CompanyId = company.Id, MeasuredAt = at, FuelKey = "MDO", RobTonnes = rob, Source = "Sounding report", Reference = reference,
    };

    private static async Task Leg(FleetService fleet, Actor actor, Ship ship, string no, string from, string to, DateTime dep, DateTime arr,
        decimal distance, decimal hfo)
    {
        var result = await fleet.RecordVoyage(actor, ship.Imo, new VoyageRequest(from, to, DateOnly.FromDateTime(dep), DateOnly.FromDateTime(arr),
            distance, Math.Round((decimal)(arr - dep).TotalHours, 1), [new FuelEntryRequest("HFO", hfo, null, null, false)], 0, false,
            DepartureTime: dep.ToString("HH:mm"), ArrivalTime: arr.ToString("HH:mm"), VoyageNo: no));
        if (!result.IsSuccess) throw new InvalidOperationException($"Demo voyage {no} {from}→{to}: {result.Error}");
    }

    private static async Task Stay(FleetService fleet, Actor actor, Ship ship, string no, string port, DateTime arr, DateTime dep, decimal mgo)
    {
        var result = await fleet.RecordVoyage(actor, ship.Imo, new VoyageRequest(port, port, DateOnly.FromDateTime(dep), DateOnly.FromDateTime(arr),
            null, null, [new FuelEntryRequest("MDO", mgo, null, "Within port", false, "At berth")], 0, false,
            DepartureTime: dep.ToString("HH:mm"), ArrivalTime: arr.ToString("HH:mm"), PortActivity: "At berth", PortStay: true, VoyageNo: no));
        if (!result.IsSuccess) throw new InvalidOperationException($"Demo port stay {no} {port}: {result.Error}");
    }

    private static async Task EnsureUser(UserManager<ApplicationUser> users, string name, string email, string fullName, Organization org, OrgRole role)
    {
        if (await users.FindByNameAsync(name) is not null) return;
        var user = new ApplicationUser
        {
            UserName = name, Email = email, EmailConfirmed = true, FullName = fullName, OrganizationId = org.Id, Role = role,
            PhoneNumber = "+90 212 000 00 00",
        };
        var created = await users.CreateAsync(user, DbSeeder.DefaultPassword);
        if (!created.Succeeded) throw new InvalidOperationException($"Demo user {name}: {string.Join(", ", created.Errors.Select(e => e.Code))}");
        foreach (var (type, value) in new[] { ("mrv:address", "Rıhtım Caddesi 1"), ("mrv:city", "İstanbul"), ("mrv:country", "Türkiye") })
            await users.AddClaimAsync(user, new Claim(type, value));
    }
}
