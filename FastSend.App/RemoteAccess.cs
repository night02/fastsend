using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace FastSend.App;

internal sealed record NetworkReport(
    bool TailscaleDetected,
    string TailscaleIp,
    bool HasPrivate,
    bool HasPublic,
    string Summary);

/// <summary>
/// Descoberta e seleção de endereços para conexões entre casas diferentes.
/// Nada é enviado para servidores: apenas montamos a lista de IPs que entra
/// no convite FS-/FSF- e verificamos portas locais/remotas.
/// </summary>
internal static class RemoteAccess
{
    public static bool IsTailscaleIp(string host)
    {
        if (!IPAddress.TryParse(host, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork)
            return false;

        var b = ip.GetAddressBytes();
        return b[0] == 100 && b[1] is >= 64 and <= 127; // 100.64.0.0/10
    }

    public static bool IsPrivateIp(string host)
    {
        if (!IPAddress.TryParse(host, out var ip)) return false;
        var b = ip.GetAddressBytes();
        if (b.Length != 4) return false;
        return IPAddress.IsLoopback(ip) ||
               b[0] == 10 ||
               (b[0] == 172 && b[1] is >= 16 and <= 31) ||
               (b[0] == 192 && b[1] == 168) ||
               (b[0] == 169 && b[1] == 254);
    }

    public static NetworkReport Inspect()
    {
        var endpoints = NetHelpers.LocalEndpoints(CtrlProto.ControlPort);
        var hosts = endpoints.Select(e => e.Host).Distinct().ToList();
        var tailscale = hosts.FirstOrDefault(IsTailscaleIp) ?? "—";
        var hasTailscale = InterfaceLooksLikeTailscale() || tailscale != "—";
        var hasPrivate = hosts.Any(IsPrivateIp);
        var hasPublic = hosts.Any(h => !IsPrivateIp(h) && !IsTailscaleIp(h) &&
                                       IPAddress.TryParse(h, out var ip) &&
                                       ip.AddressFamily == AddressFamily.InterNetwork);

        var summary = hasTailscale
            ? $"Tailscale detectado ({tailscale}). Convites podem atravessar casas diferentes."
            : hasPublic
                ? "IP público detectado. Confira o port forwarding do roteador."
                : hasPrivate
                    ? "Apenas IP privado detectado. Use Tailscale ou informe IP/DDNS público."
                    : "Nenhum endereço utilizável detectado.";

        return new NetworkReport(hasTailscale, tailscale, hasPrivate, hasPublic, summary);
    }

    private static bool InterfaceLooksLikeTailscale()
    {
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            var name = (ni.Name + " " + ni.Description).ToLowerInvariant();
            if (name.Contains("tailscale", StringComparison.Ordinal) &&
                ni.OperationalStatus == OperationalStatus.Up)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Monta a lista final de endereços do convite: Tailscale primeiro, depois
    /// IP/DDNS público informado pelo usuário, depois os demais IPs locais.
    /// </summary>
    public static List<(string Host, int Port)> BuildEndpoints(
        int port,
        string? publicHost,
        IEnumerable<(string Host, int Port)>? local = null)
    {
        var localList = (local ?? NetHelpers.LocalEndpoints(port)).ToList();
        var result = new List<(string Host, int Port)>();

        void Add(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return;
            if (!IPAddress.TryParse(host, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork)
                return;
            if (result.Any(e => e.Host == host && e.Port == port)) return;
            result.Add((host, port));
        }

        foreach (var ep in localList.Where(e => IsTailscaleIp(e.Host))) Add(ep.Host);
        foreach (var ip in ResolvePublicHost(publicHost)) Add(ip);
        foreach (var ep in localList.Where(e => !IsTailscaleIp(e.Host) && !IsPrivateIp(e.Host))) Add(ep.Host);
        foreach (var ep in localList.Where(e => IsPrivateIp(e.Host))) Add(ep.Host);

        if (result.Count == 0) result.Add(("127.0.0.1", port));
        return result.Take(8).ToList();
    }

    private static IEnumerable<string> ResolvePublicHost(string? host)
    {
        var value = (host ?? "").Trim();
        if (value.Length == 0) yield break;
        if (value.Contains(':', StringComparison.Ordinal))
            value = value[..value.LastIndexOf(':')];

        if (IPAddress.TryParse(value, out var ip))
        {
            if (ip.AddressFamily == AddressFamily.InterNetwork) yield return value;
            yield break;
        }

        var resolved = Array.Empty<string>();
        try
        {
            resolved = Dns.GetHostAddresses(value)
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
                .Take(2)
                .Select(a => a.ToString())
                .ToArray();
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "ddns-resolve");
        }
        foreach (var address in resolved) yield return address;
    }

    public static async Task<(bool Ok, string Message)> ProbeAsync(string host, int port, TimeSpan timeout)
    {
        using var client = new TcpClient();
        using var cts = new CancellationTokenSource(timeout);
        try
        {
            await client.ConnectAsync(host, port, cts.Token);
            return (true, $"{host}:{port} respondeu.");
        }
        catch (Exception ex)
        {
            return (false, $"{host}:{port} falhou: {ex.GetType().Name}");
        }
    }

    public static async Task<(bool Ok, string Message)> ProbeAsync(
        IEnumerable<(string Host, int Port)> endpoints,
        TimeSpan timeout)
    {
        var list = endpoints.Take(8).ToList();
        if (list.Count == 0) return (false, "Nenhum endereço para testar.");

        foreach (var ep in list)
        {
            var (ok, message) = await ProbeAsync(ep.Host, ep.Port, timeout);
            if (ok) return (true, message);
        }
        return (false, "Nenhum endereço respondeu. Verifique Tailscale, firewall e port forwarding.");
    }
}
