using MrvTr.Infrastructure.Email;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MrvTr.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace MrvTr.Tests;

/// <summary>
/// İzole (Testcontainers) PostgreSQL üzerinde çalışan bir test-ömürlü uygulama fabrikası.
/// Geliştirme ortamını zorlar → başlangıçta göçler uygulanır + örnek veri tohumlanır (DbSeeder),
/// böylece "kim neyi görür" testi gerçek şemaya ve gerçek tohum veriye karşı koşar.
/// </summary>
public sealed class PostgresApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17-alpine")
        .Build();

    public RecordingEmailSender? Mail { get; private set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development"); // DbSeeder (göç + tohum) yalnız Development'ta koşar
        // Testler aynı istemciden dakikada yüzlerce kez giriş yapar; istek sınırlama kendi testinde açılır (SecurityHardeningTests)
        builder.UseSetting("RateLimiting:Enabled", "false");
        builder.UseSetting("Jobs:Enabled", "false");
        // Production ortamını taklit eden testler için: geliştirme parolası içermeyen bir bağlantı dizesi
        // (DbContext aşağıda izole konteynere çevrildiği için bu dize hiç kullanılmaz; Development'ta appsettings.Development.json ezer)
        builder.UseSetting("ConnectionStrings:Default", "Host=unused;Database=unused;Username=unused;Password=unused");

        // Minimal hosting'de AddInfrastructure bağlantı dizesini Program'ın üst-düzey kodunda
        // (builder.Build()'den ÖNCE) okur; ConfigureAppConfiguration override'ı geç kalır ve
        // uygulama appsettings'teki dev DB'ye (localhost:5432) bağlanır. Bu yüzden DbContext
        // kaydını burada — uygulama servisleri kurulduktan SONRA — izole konteynere çeviriyoruz.
        builder.ConfigureServices(services =>
        {
            var toRemove = services
                .Where(d => d.ServiceType == typeof(DbContextOptions<MrvTrDbContext>)
                         || d.ServiceType == typeof(DbContextOptions)
                         || d.ServiceType == typeof(MrvTrDbContext))
                .ToList();
            foreach (var d in toRemove) services.Remove(d);

            services.AddDbContext<MrvTrDbContext>(o => o.UseNpgsql(_db.GetConnectionString()));

            // giden e-postalar testte kaydedilir (SMTP yok)
            foreach (var d in services.Where(d => d.ServiceType == typeof(MrvTr.Infrastructure.Email.EmailSender)).ToList()) services.Remove(d);
            services.AddSingleton<MrvTr.Infrastructure.Email.EmailSender>(sp => Mail ??= new RecordingEmailSender(
                sp.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>(),
                sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<MrvTr.Infrastructure.Email.EmailSender>>()));
        });
    }

    // xUnit IAsyncLifetime (Task döner) WebApplicationFactory.DisposeAsync (ValueTask döner)
    // ile aynı ada sahip → arayüzü açıkça uygula, çakışmayı böyle çöz.
    async Task IAsyncLifetime.InitializeAsync() => await _db.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _db.DisposeAsync();
        await base.DisposeAsync();
    }
}

/// <summary>
/// M1 kabul testi (rapor Böl.16.8, YG-006/060/007; Tablo 42): gemi listesi SUNUCU TARAFINDA
/// kuruma/ilişkiye göre süzülür. Arayüz gizlemeye güvenilmez — yetkisiz veri hiç dönmemeli.
/// </summary>
public class RoleVisibilityTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private async Task<HttpClient> LoginAsAsync(string user)
    {
        var client = factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login",
            new { username = user, password = DbSeeder.DefaultPassword });
        resp.EnsureSuccessStatusCode();
        return client;
    }

    [Theory]
    [InlineData("sirket", 3)]        // yalnız sorumluluk dönemi olan gemiler
    [InlineData("digersirket", 1)]   // kurum izolasyonu — başka şirketin gemisini göremez
    [InlineData("dogrulayici", 2)]   // yalnız atandığı gemiler
    [InlineData("idare", 0)]         // RAPORA BİREBİR: idare yalnız kendisine SUNULMUŞ rapor / planı olan gemiyi görür (Tablo 42); tohumda yok → 0 (AuthorityVisibilityTests)
    [InlineData("sistem", 0)]        // sistem yönetimi — iş verisi görmez (YG-007)
    public async Task Each_actor_sees_only_the_ships_it_is_entitled_to(string user, int expectedCount)
    {
        var client = await LoginAsAsync(user);

        var result = await client.GetFromJsonAsync<ShipsEnvelope>("/api/ships");

        Assert.NotNull(result);
        Assert.Equal(expectedCount, result!.Count);
        Assert.Equal(expectedCount, result.Ships.Count);
    }

    [Fact]
    public async Task Verifier_cannot_see_an_unassigned_ship()
    {
        var client = await LoginAsAsync("dogrulayici");

        var result = await client.GetFromJsonAsync<ShipsEnvelope>("/api/ships");

        Assert.NotNull(result);
        // 9238064, atanmamış (digersirket'in) gemi — doğrulayıcının listesinde olmamalı
        Assert.DoesNotContain(result!.Ships, s => s.Imo == "9238064");
    }

    [Fact]
    public async Task Unauthenticated_request_is_rejected_server_side()
    {
        var client = factory.CreateClient();

        var resp = await client.GetAsync("/api/ships");

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    private sealed record ShipsEnvelope(string Workspace, int Count, List<ShipDto> Ships);
    private sealed record ShipDto(Guid Id, string Imo, string Name, string? ShipType, string? Flag);
}

/// <summary>Testte gönderilen e-postaları kaydeder.</summary>
public class RecordingEmailSender(Microsoft.Extensions.Configuration.IConfiguration config,
    Microsoft.Extensions.Logging.ILogger<MrvTr.Infrastructure.Email.EmailSender> log) : MrvTr.Infrastructure.Email.EmailSender(config, log)
{
    public System.Collections.Concurrent.ConcurrentQueue<(string To, string Subject)> Sent { get; } = new();
    /// <summary>Alıcının dil tercihi (gerçek gönderici kullanıcı ayarından okur); yoksa Türkçe.</summary>
    public System.Collections.Concurrent.ConcurrentDictionary<string, string> Lang { get; } = new();
    protected override Task<(string lang, bool active)> RecipientAsync(string email) =>
        Task.FromResult((Lang.TryGetValue(email, out var l) ? l : "tr", true));
    public override Task SendAsync(string to, string subject, string htmlBody, CancellationToken token = default)
    {
        Sent.Enqueue((to, subject));
        return Task.CompletedTask;
    }
}
