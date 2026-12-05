using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace MrvTr.Infrastructure.Files;

public enum ScanVerdict { Clean, Infected, Unavailable }

/// <summary>Yüklenen dosyanın virüs taraması.</summary>
public interface IVirusScanner
{
    /// <summary>Tarama yapılandırılmış mı? (değilse her dosya Clean sayılır)</summary>
    bool Enabled { get; }
    Task<(ScanVerdict Verdict, string? Detail)> ScanAsync(byte[] content, CancellationToken token);
}

/// <summary>
/// ClamAV (clamd) ile tarama: Security:ClamAv:Host (ve Port, varsayılan 3310) tanımlıysa her dosya INSTREAM ile taranır.
/// Tanımlı değilse tarama yapılmaz (geliştirme). Tanımlıyken clamd'ye ulaşılamazsa "Unavailable" döner ve dosya kabul edilmez.
/// </summary>
public sealed class ClamAvScanner(IConfiguration config) : IVirusScanner
{
    public bool Enabled => !string.IsNullOrWhiteSpace(config["Security:ClamAv:Host"]);

    public async Task<(ScanVerdict Verdict, string? Detail)> ScanAsync(byte[] content, CancellationToken token)
    {
        if (!Enabled) return (ScanVerdict.Clean, null);
        try
        {
            using var client = new TcpClient();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            await client.ConnectAsync(config["Security:ClamAv:Host"]!, config.GetValue("Security:ClamAv:Port", 3310), timeout.Token);
            await using var stream = client.GetStream();
            await stream.WriteAsync("zINSTREAM\0"u8.ToArray(), timeout.Token);
            for (var offset = 0; offset < content.Length; offset += 64 * 1024)
            {
                var length = Math.Min(64 * 1024, content.Length - offset);
                await stream.WriteAsync(BitConverter.GetBytes(System.Net.IPAddress.HostToNetworkOrder(length)), timeout.Token);
                await stream.WriteAsync(content.AsMemory(offset, length), timeout.Token);
            }
            await stream.WriteAsync(new byte[4], timeout.Token);   // akış sonu
            var buffer = new byte[1024];
            var read = await stream.ReadAsync(buffer, timeout.Token);
            var reply = Encoding.ASCII.GetString(buffer, 0, read).TrimEnd('\0', '\n');
            return reply.EndsWith("OK", StringComparison.Ordinal) ? (ScanVerdict.Clean, null)
                : reply.EndsWith("FOUND", StringComparison.Ordinal) ? (ScanVerdict.Infected, reply)
                : (ScanVerdict.Unavailable, reply);
        }
        catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException)
        {
            return (ScanVerdict.Unavailable, ex.Message);
        }
    }
}
