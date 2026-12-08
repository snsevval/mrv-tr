using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Infrastructure.Email;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>İş ölçümleri kaydedilir; e-posta kuyruğu birikince sağlık kontrolü "Degraded" der ama sunucu trafikten çıkmaz.</summary>
public class ObservabilityTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private sealed class Recorder : IDisposable
    {
        private readonly MeterListener listener = new();
        public List<(string Name, long Value, Dictionary<string, object?> Tags)> Measurements { get; } = [];

        public Recorder()
        {
            listener.InstrumentPublished = (instrument, l) => { if (instrument.Meter.Name == "MrvTr") l.EnableMeasurementEvents(instrument); };
            listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
            {
                lock (Measurements) Measurements.Add((instrument.Name, value, tags.ToArray().ToDictionary(t => t.Key, t => t.Value)));
            });
            listener.Start();
        }

        public bool Has(string name, Func<Dictionary<string, object?>, bool> match)
        {
            lock (Measurements) return Measurements.Any(m => m.Name == name && match(m.Tags));
        }

        public void Dispose() => listener.Dispose();
    }

    private async Task<HttpClient> LoginAsync(string user)
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword })).EnsureSuccessStatusCode();
        return client;
    }

    [Fact]
    public async Task Rejected_report_transition_and_failed_login_are_measured()
    {
        using var recorder = new Recorder();
        var sirket = await LoginAsync("sirket");
        var created = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2018 });
        var id = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString();
        var verifier = await LoginAsync("dogrulayici");
        await verifier.PostAsJsonAsync($"/api/emission-reports/{id}/transition", new { trigger = "Gonder" });   // şirketin işi: reddedilir

        await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { username = "sirket", password = "yanlis-parola" });

        Assert.True(recorder.Has("mrvtr.report.transitions", t => (string?)t["trigger"] == "Gonder" && (string?)t["outcome"] == "Forbidden"));
        Assert.True(recorder.Has("mrvtr.login.failures", _ => true));
    }

    [Fact]
    public async Task Undeliverable_email_makes_health_degraded_without_taking_the_server_out_of_traffic()
    {
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MrvTrDbContext>();
            db.OutgoingEmails.Add(new OutgoingEmail { To = "x@example.com", Subject = "teslim edilemedi", HtmlBody = "x", Attempts = EmailDispatcher.MaxAttempts });
            await db.SaveChangesAsync();
        }

        var response = await factory.CreateClient().GetAsync("/api/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);   // Degraded: yük dengeleyici trafiği kesmez
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Degraded", body.GetProperty("status").GetString());
        Assert.Equal("Degraded", body.GetProperty("checks").GetProperty("email-outbox").GetString());
        Assert.Equal("Healthy", body.GetProperty("checks").GetProperty("database").GetString());
    }
}
