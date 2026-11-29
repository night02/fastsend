using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace FastSend.App;

/// <summary>
/// Conecta ao relay TCP do FastSend, faz hello/paired e retorna um Stream bruto.
/// Após "paired", a conexão vira um pipe de bytes opacos para o protocolo FastSend.
/// </summary>
internal static class RelayClient
{
    public static async Task<TransportConnection> ConnectAndPairAsync(string relayUrl, string session, string role, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(relayUrl)) throw new InvalidOperationException("URL de relay não configurada.");
        if (string.IsNullOrWhiteSpace(session)) throw new InvalidOperationException("Sessão de relay ausente.");

        var (host, port) = ParseRelayEndpoint(relayUrl);
        var client = new TcpClient { NoDelay = true };
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(30));
            await client.ConnectAsync(host, port, cts.Token);
            var stream = client.GetStream();

            var hello = JsonSerializer.Serialize(new { op = "hello", v = 1, role, session }) + "\n";
            var helloBytes = Encoding.UTF8.GetBytes(hello);
            await stream.WriteAsync(helloBytes, cts.Token);
            await stream.FlushAsync(cts.Token);

            var lineBuf = new List<byte>(256);
            var one = new byte[1];
            while (true)
            {
                var n = await stream.ReadAsync(one, cts.Token);
                if (n == 0) throw new IOException("Relay fechou a conexão antes do pareamento.");
                if (one[0] == (byte)'\n')
                {
                    var line = Encoding.UTF8.GetString(lineBuf.ToArray()).Trim();
                    lineBuf.Clear();
                    if (line.Length == 0) continue;
                    using var doc = JsonDocument.Parse(line);
                    var op = doc.RootElement.TryGetProperty("op", out var opEl) ? opEl.GetString() : null;
                    if (op == "waiting") continue;
                    if (op == "paired") break;
                    if (op == "error")
                    {
                        var code = doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() : "error";
                        var message = doc.RootElement.TryGetProperty("message", out var m) ? m.GetString() : "Erro no relay.";
                        throw new IOException($"Relay: {code}: {message}");
                    }
                    continue;
                }
                lineBuf.Add(one[0]);
                if (lineBuf.Count > 64 * 1024) throw new IOException("Resposta de relay inválida.");
            }

            return new TransportConnection(stream, client, "relay");
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private static (string Host, int Port) ParseRelayEndpoint(string relayUrl)
    {
        var raw = relayUrl.Trim();
        if (raw.StartsWith("ws://", StringComparison.OrdinalIgnoreCase) ||
            raw.StartsWith("wss://", StringComparison.OrdinalIgnoreCase) ||
            raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            raw.StartsWith("tcp://", StringComparison.OrdinalIgnoreCase))
        {
            var uri = new Uri(raw);
            var port = uri.Port > 0 ? uri.Port : (uri.Scheme is "wss" or "https" ? 443 : 8080);
            return (uri.Host, port);
        }
        var at = raw.LastIndexOf(':');
        if (at > 0 && int.TryParse(raw[(at + 1)..], out var p) && p > 0 && p <= 65535)
            return (raw[..at], p);
        return (raw, 8080);
    }
}
