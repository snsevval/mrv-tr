using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>THETIS C16 "Upload MP through XML": teknik doğrulama, log, gönderimle planın tamamen değişmesi.</summary>
public class MonitoringPlanXmlTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return c;
    }

    private static string Plan(string imo, string flag = "<Flag>MT</Flag>") => $"""
        <MonitoringPlan>
          <Ship><IMO>{imo}</IMO><Name>ALLEGRI</Name><ShipType>CONTAINER_SHIP</ShipType>{flag}</Ship>
          <Owner><Name>Owner Ltd</Name><Country>MT</Country></Owner>
          <MeasuringEquipment><Equipment><Name>Flow meter</Name><AppliedTo>FUEL_LINE</AppliedTo></Equipment></MeasuringEquipment>
          <EmissionSources><EmissionSource><SourceType>MAIN_ENGINE</SourceType><Name>Engine #1</Name><FuelType>HFO</FuelType>
            <MonitoringMethod>A</MonitoringMethod><MeasuringEquipment>Flow meter</MeasuringEquipment>
            <UncertaintyBasis>DEFAULT</UncertaintyBasis><Uncertainty>2.5</Uncertainty></EmissionSource></EmissionSources>
          <FuelTypesAndEmissionFactors><FuelTypeEF><Origin>FOSSIL</Origin><FuelType>HFO</FuelType><Reference>DEFAULT</Reference></FuelTypeEF></FuelTypesAndEmissionFactors>
          <Procedures><Procedure code="CARGO_GAP"><Title>Gap</Title></Procedure></Procedures>
        </MonitoringPlan>
        """;

    private static async Task<JsonElement> Upload(HttpClient c, string xml, bool submit) =>
        JsonDocument.Parse(await (await c.PostAsJsonAsync("/api/monitoring-plans/xml",
            new { fileName = "mp.xml", content = xml, regime = "FuelEu", submit })).Content.ReadAsStringAsync()).RootElement;

    [Fact]
    public async Task Missing_flag_is_an_error_and_blocks_submit_then_valid_file_overwrites_plan()
    {
        var sirket = await LoginAsync("sirket");
        var bad = await Upload(sirket, $"<MonitoringPlans>{Plan("9127459", flag: "")}</MonitoringPlans>", submit: true);
        Assert.Equal(1, bad.GetProperty("errors").GetInt32());
        Assert.False(bad.GetProperty("submitted").GetBoolean());
        Assert.Contains(bad.GetProperty("log").EnumerateArray(), l => l.GetProperty("message").GetString()!.Contains("Ship/Flag"));

        var ok = await Upload(sirket, $"<MonitoringPlans>{Plan("9127459")}</MonitoringPlans>", submit: true);
        Assert.Equal(0, ok.GetProperty("errors").GetInt32());
        Assert.True(ok.GetProperty("submitted").GetBoolean());
        var planId = ok.GetProperty("uploaded")[0].GetProperty("planId").GetString();
        var plan = JsonDocument.Parse(await sirket.GetStringAsync($"/api/monitoring-plans/{planId}")).RootElement;
        Assert.Equal("Taslak", plan.GetProperty("status").GetString());   // doğrulayıcıya otomatik gönderilmez
        Assert.Equal("Malta", plan.GetProperty("sections").GetProperty("ship").GetProperty("flag").GetString());
        Assert.Equal("3.114", plan.GetProperty("sections").GetProperty("fuelTypes")[0].GetProperty("factor").GetString());
        Assert.Equal("Gap", plan.GetProperty("sections").GetProperty("cargoGap")[0].GetString());
        Assert.Single(plan.GetProperty("sources").EnumerateArray());
        Assert.Single(plan.GetProperty("equipment").EnumerateArray());

        // ikinci yükleme planı tamamen değiştirir (eski kaynak/ekipman kalmaz)
        var again = await Upload(sirket, $"<MonitoringPlans>{Plan("9127459")}</MonitoringPlans>", submit: true);
        Assert.Equal(planId, again.GetProperty("uploaded")[0].GetProperty("planId").GetString());
        var plan2 = JsonDocument.Parse(await sirket.GetStringAsync($"/api/monitoring-plans/{planId}")).RootElement;
        Assert.Single(plan2.GetProperty("sources").EnumerateArray());
    }

    [Fact]
    public async Task More_than_25_plans_foreign_ship_and_dtd_are_rejected()
    {
        var sirket = await LoginAsync("sirket");
        var many = await Upload(sirket, $"<MonitoringPlans>{string.Concat(Enumerable.Repeat(Plan("9127459"), 26))}</MonitoringPlans>", submit: false);
        Assert.Equal(1, many.GetProperty("errors").GetInt32());

        var foreign = await Upload(sirket, $"<MonitoringPlans>{Plan("9238064")}</MonitoringPlans>", submit: false);   // company2'nin gemisi
        Assert.Contains(foreign.GetProperty("log").EnumerateArray(), l => l.GetProperty("message").GetString()!.Contains("not in your fleet"));

        var xxe = await Upload(sirket, """<?xml version="1.0"?><!DOCTYPE x [<!ENTITY e SYSTEM "file:///etc/passwd">]><MonitoringPlans>&e;</MonitoringPlans>""", submit: true);
        Assert.Equal(1, xxe.GetProperty("errors").GetInt32());
        Assert.False(xxe.GetProperty("submitted").GetBoolean());
    }

    [Fact]
    public async Task Verifier_cannot_upload()
    {
        var dogrulayici = await LoginAsync("dogrulayici");
        var resp = await dogrulayici.PostAsJsonAsync("/api/monitoring-plans/xml", new { fileName = "a.xml", content = "<MonitoringPlans/>", regime = "Mrv" });
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }
}
