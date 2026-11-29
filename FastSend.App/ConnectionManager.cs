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

/// <summary>
/// Relay TCP com pareamento por sessão. Transporta bytes opacos após o pareamento;
/// o protocolo FastSend (handshake + AES-GCM) roda por cima.
/// </summary>
internal sealed class RelayTransport
{
    private readonly string? _baseUrl;
    private readonly string? _session;

    public RelayTransport(string? baseUrl, string? session = null)
    {
        _baseUrl = string.IsNullOrWhiteSpace(baseUrl) ? null : baseUrl.Trim();
        _session = string.IsNullOrWhiteSpace(session) ? null : session.Trim();
    }

    public bool IsAvailable => !string.IsNullOrWhiteSpace(_baseUrl) && !string.IsNullOrWhiteSpace(_session);
    public string Kind => "relay";

    public async Task<TransportConnection> ConnectAsync(CancellationToken ct)
    {
        if (!IsAvailable)
            throw new InvalidOperationException("Relay não configurado. Configure URL e sessão de relay.");
        return await RelayClient.ConnectAndPairAsync(_baseUrl!, _session!, "receiver", ct);
    }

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
        string? relaySession = null,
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
        Exception? directError = null;
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeout);
            var connection = await NetHelpers.ConnectAnyTransportAsync(list, cts.Token);
            return new ConnectionResult(
                Ok: true,
                Connection: connection,
                TransportKind: connection.Kind,
                Endpoint: null,
                Rtt: TimeSpan.FromMilliseconds(stopwatch.ElapsedMilliseconds),
                Error: null,
                UsedRelay: false);
        }
        catch (Exception ex)
        {
            directError = ex;
        }

        var relay = new RelayTransport(relayUrl, relaySession);
        if (relay.IsAvailable)
        {
            try
            {
                using var relayCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                relayCts.CancelAfter(TimeSpan.FromSeconds(30));
                var relayConnection = await relay.ConnectAsync(relayCts.Token);
                return new ConnectionResult(
                    Ok: true,
                    Connection: relayConnection,
                    TransportKind: "relay",
                    Endpoint: relayUrl?.Trim(),
                    Rtt: TimeSpan.FromMilliseconds(stopwatch.ElapsedMilliseconds),
                    Error: null,
                    UsedRelay: true);
            }
            catch (Exception ex)
            {
                return new ConnectionResult(
                    Ok: false,
                    Connection: null,
                    TransportKind: "none",
                    Endpoint: null,
                    Rtt: null,
                    Error: $"Direto: {directError?.Message}; Relay: {ex.Message}",
                    UsedRelay: false);
            }
        }

        return new ConnectionResult(
            Ok: false,
            Connection: null,
            TransportKind: "none",
            Endpoint: null,
            Rtt: null,
            Error: directError?.Message,
            UsedRelay: false);
    }
}
