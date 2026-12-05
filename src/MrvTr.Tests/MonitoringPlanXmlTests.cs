using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Application.Plans.Xml;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>THETIS C16 "Upload MP through XML": teknik doğrulama, sayaçlar, log, gönderimle planın tamamen değişmesi.</summary>
public class MonitoringPlanXmlTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    private static string Plan(string imo, string flag = "<flag>MT</flag>") => $"""
        <monitoringPlan shipImoNumber="{imo}">
          <particulars><creationDate>06-12-2025</creationDate></particulars>
          <ship><name>ALLEGRI</name><shipType>CONTAINER</shipType><grossTonnage>156020</grossTonnage>{flag}<ownerName>Owner Ltd</ownerName></ship>
          <company><number>5412542</number><name>Mike Wood Shipping</name></company>
          <measuringEquipment><measuringEquipmentEntry><name>Flow meter</name><appliedToCode>FUEL_LINE</appliedToCode></measuringEquipmentEntry></measuringEquipment>
          <emissionSources><emissionSourceEntry><emissionSourceTypeCode>MAIN_ENGINE</emissionSourceTypeCode><name>Engine #1</name>
            <fuelTypeCode>HFO</fuelTypeCode><monitoringMethodCode>METHOD_A</monitoringMethodCode><measuringEquipmentName>Flow meter</measuringEquipmentName>
            <uncertaintyTypeCode>DEFAULT</uncertaintyTypeCode><uncertainty>2.5</uncertainty></emissionSourceEntry></emissionSources>
          <fuelTypes><fuelTypeEntry><fuelOriginCode>FOSSIL</fuelOriginCode><fuelTypeCode>HFO</fuelTypeCode><referenceCode>DEFAULT</referenceCode></fuelTypeEntry></fuelTypes>
          <procedures><procedureEntry code="CARGO_GAP"><title>Gap</title></procedureEntry></procedures>
        </monitoringPlan>
        """;

    private static async Task<JsonElement> Upload(HttpClient c, string xml, bool submit) =>
        JsonDocument.Parse(await (await c.PostAsJsonAsync("/api/monitoring-plans/xml",
            new { fileName = "mp.xml", content = xml, regime = "FuelEu", submit })).Content.ReadAsStringAsync()).RootElement;

    [Fact]
    public async Task Missing_flag_is_an_error_and_blocks_submit_then_valid_file_overwrites_plan()
    {
        var sirket = await LoginAsync("sirket");
        var bad = await Upload(sirket, $"<monitoringPlans>{Plan("9127459", flag: "<flag></flag>")}</monitoringPlans>", submit: true);
        Assert.Equal(1, bad.GetProperty("errors").GetInt32());
        Assert.Equal(1, bad.GetProperty("shipsFound").GetInt32());
        Assert.Equal(1, bad.GetProperty("discarded").GetInt32());
        Assert.False(bad.GetProperty("submitted").GetBoolean());
        Assert.Equal("9127459: ship -> monitoringPlanShip.flag: Please enter a value",
            bad.GetProperty("log")[0].GetProperty("message").GetString());

        var ok = await Upload(sirket, $"<monitoringPlans>{Plan("9127459")}</monitoringPlans>", submit: true);
        Assert.Equal(0, ok.GetProperty("errors").GetInt32());
        Assert.True(ok.GetProperty("submitted").GetBoolean());
        Assert.Equal(1, ok.GetProperty("newReady").GetInt32() + ok.GetProperty("existingReady").GetInt32());

        var list = JsonDocument.Parse(await sirket.GetStringAsync("/api/monitoring-plans")).RootElement.GetProperty("plans");
        var planId = list.EnumerateArray().First(p => p.GetProperty("imo").GetString() == "9127459" && p.GetProperty("regime").GetString() == "FuelEu"
            && p.GetProperty("status").GetString() == "Taslak").GetProperty("id").GetString();
        var plan = JsonDocument.Parse(await sirket.GetStringAsync($"/api/monitoring-plans/{planId}")).RootElement;
        Assert.Equal("Taslak", plan.GetProperty("status").GetString());   // doğrulayıcıya otomatik gönderilmez
        Assert.Equal("2025-12-06", plan.GetProperty("creationDate").GetString());
        var sections = plan.GetProperty("sections");
        Assert.Equal("Malta", sections.GetProperty("ship").GetProperty("flag").GetString());
        Assert.Equal("Owner Ltd", sections.GetProperty("owner").GetProperty("name").GetString());
        Assert.Equal("3.114", sections.GetProperty("fuelTypes")[0].GetProperty("factor").GetString());
        Assert.Equal("Gap", sections.GetProperty("cargoGap")[0].GetString());
        Assert.Single(plan.GetProperty("sources").EnumerateArray());

        // ikinci yükleme mevcut planı günceller ve tamamen değiştirir
        var again = await Upload(sirket, $"<monitoringPlans>{Plan("9127459")}</monitoringPlans>", submit: true);
        Assert.Equal(1, again.GetProperty("existingReady").GetInt32());
        var plan2 = JsonDocument.Parse(await sirket.GetStringAsync($"/api/monitoring-plans/{planId}")).RootElement;
        Assert.Single(plan2.GetProperty("sources").EnumerateArray());
        Assert.Single(plan2.GetProperty("equipment").EnumerateArray());
        // B3: üzerine yazılan içerik kaybolmaz — yüklemeden önce otomatik belge sürümü alınır
        Assert.Contains(plan2.GetProperty("documentVersions").EnumerateArray(),
            v => (v.GetProperty("observations").GetString() ?? "").StartsWith("Automatic version before XML upload"));
    }

    [Fact]
    public async Task More_than_25_plans_foreign_ship_and_dtd_are_rejected()
    {
        var sirket = await LoginAsync("sirket");
        var many = await Upload(sirket, $"<monitoringPlans>{string.Concat(Enumerable.Repeat(Plan("9127459"), 26))}</monitoringPlans>", submit: false);
        Assert.Equal(1, many.GetProperty("errors").GetInt32());

        var foreign = await Upload(sirket, $"<monitoringPlans>{Plan("9238064")}</monitoringPlans>", submit: false);   // company2'nin gemisi
        Assert.Equal(1, foreign.GetProperty("shipsNotFound").GetInt32());
        Assert.Contains(foreign.GetProperty("log").EnumerateArray(), l => l.GetProperty("message").GetString() == "9238064: Ship not found in My Fleet list");

        var xxe = await Upload(sirket, """<?xml version="1.0"?><!DOCTYPE x [<!ENTITY e SYSTEM "file:///etc/passwd">]><monitoringPlans>&e;</monitoringPlans>""", submit: true);
        Assert.Equal(1, xxe.GetProperty("errors").GetInt32());
        Assert.False(xxe.GetProperty("submitted").GetBoolean());
    }

    [Fact]
    public async Task Verifier_cannot_upload()
    {
        var dogrulayici = await LoginAsync("dogrulayici");
        var resp = await dogrulayici.PostAsJsonAsync("/api/monitoring-plans/xml", new { fileName = "a.xml", content = "<monitoringPlans/>", regime = "Mrv" });
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    /// <summary>Support › Bulk_Upload_Material.zip içindeki örnek dosyalar ayrıştırıcıyla uyumlu olmalı.</summary>
    [Theory]
    [InlineData("MP_sample_1_ship.xml", 1)]
    [InlineData("MP_sample_2_ships.xml", 2)]
    public void Bundled_samples_have_no_errors(string file, int plans)
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "tools", "bulk-upload"))) dir = Path.GetDirectoryName(dir);
        Assert.NotNull(dir);
        var (parsed, log) = MpXmlParser.Parse(File.ReadAllText(Path.Combine(dir!, "tools", "bulk-upload", file)));
        Assert.Equal(plans, parsed.Count);
        Assert.Empty(log);
    }
}
