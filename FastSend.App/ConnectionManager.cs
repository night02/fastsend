using System.Diagnostics;

namespace FastSend.App;

/// <summary>Resultado da tentativa de conexão preferencial do Connection Manager.</summary>
internal sealed record ConnectionResult(
    bool Ok,
    TransportConnection? Connection,
    string TransportKind,
    string? Endpoint,
    TimeSpan? Rtt,
    string? Error,
    bool UsedRelay);

internal interface ITransportRelay
{
    bool IsAvailable { get; }
    string Kind { get; }
    Task<TransportConnection> ConnectAsync(IEnumerable<(string Host, int Port)> endpoints, CancellationToken ct);
}

/// <summary>
/// Implementação atual do relay. A infraestrutura não está configurada: enquanto
/// a URL não existir, o relay fica indisponível e o Connection Manager falha
/// por ausência de caminho, sem fingir conexão.
/// </summary>
internal sealed class RelayTransport : ITransportRelay
{
    private readonly string? _baseUrl;

    public RelayTransport(string? baseUrl)
    {
        _baseUrl = string.IsNullOrWhiteSpace(baseUrl) ? null : baseUrl!.Trim();
    }

    public bool IsAvailable => !string.IsNullOrWhiteSpace(_baseUrl);
    public string Kind => "relay";

    public Task<TransportConnection> ConnectAsync(IEnumerable<(string Host, int Port)> endpoints, CancellationToken ct) =>
        Task.FromException<TransportConnection>(new InvalidOperationException(
            IsAvailable
                ? "Relay não implementado."
                : "Relay não configurado. Configure uma URL de relay para usar esse caminho."));

    public override string ToString() => IsAvailable ? "relay-configurado" : "relay-indisponivel";
}

/// <summary>
/// Orquestra o caminho de conexão pela internet: STUN opcional + candidatos
/// preferidos (Tailscale/IP público/local) + fallback. Retorna o primeiro
/// transporte que abriu conexão; usado antes do handshake do protocolo FastSend.
/// </summary>
internal static class ConnectionManager
{
    public static async Task<ConnectionResult> ConnectAsync(
        IEnumerable<(string Host, int Port)> endpoints,
        TimeSpan timeout,
        string? stunServer = null,
        string? relayUrl = null,
        CancellationToken ct = default)
    {
        var list = endpoints.Distinct().ToList();
        var stunNeeded = list.Any(e => !RemoteAccess.IsPrivateIp(e.Host));
        if (!string.IsNullOrWhiteSpace(stunServer) && stunNeeded)
        {
            try
            {
                var stun = await NetHelpers.DiscoverStunAsync(stunServer, timeout, ct);
                foreach (var candidate in stun)
                {
                    if (!list.Any(e => string.Equals(e.Host, candidate.Host, StringComparison.OrdinalIgnoreCase) && e.Port == candidate.Port))
                        list.Add(candidate);
                }
            }
            catch
            {
                // STUN é diagnóstico opcional: nunca impede a conexão direta.
            }
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeout);
            var connection = await NetHelpers.ConnectAnyTransportAsync(list, cts.Token);
            return new ConnectionResult(
                Ok: true,
                Connection: connection,
                TransportKind: NetHelpers.IsQuicSupported ? "quic" : "tcp",
                Endpoint: null,
                Rtt: TimeSpan.FromMilliseconds(stopwatch.ElapsedMilliseconds),
                Error: null,
                UsedRelay: false);
        }
        catch (Exception ex)
        {
            var relay = new RelayTransport(relayUrl);
            if (relay.IsAvailable)
            {
                var relayConnection = await relay.ConnectAsync(list, ct);
                return new ConnectionResult(
                    Ok: true,
                    Connection: relayConnection,
                    TransportKind: "relay",
                    Endpoint: null,
                    Rtt: TimeSpan.FromMilliseconds(stopwatch.ElapsedMilliseconds),
                    Error: null,
                    UsedRelay: true);
            }
            return new ConnectionResult(
                Ok: false,
                Connection: null,
                TransportKind: "none",
                Endpoint: null,
                Rtt: null,
                Error: ex.Message,
                UsedRelay: false);
        }
    }
}
