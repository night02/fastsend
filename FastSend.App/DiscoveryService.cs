using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace FastSend.App;

internal sealed record NearbyPeer(
    string Id,
    string Name,
    string Avatar,
    int Port,
    List<(string Host, int Port)> Endpoints,
    byte[] Token,
    DateTime LastSeen);

/// <summary>
/// Descoberta local por UDP broadcast: anuncia nickname/avatar para pedidos de amizade
/// e resolve códigos de sala de 6 caracteres sem servidor nem nuvem.
/// </summary>
internal sealed class DiscoveryService : IDisposable
{
    public const int Port = 7784;

    private readonly Socket _socket;
    private readonly string _selfId;
    private readonly byte[] _token;
    private readonly byte[] _nickAd;
    private readonly ConcurrentDictionary<string, NearbyPeer> _peers = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, string> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _askSync = new();
    private readonly Dictionary<string, List<DateTime>> _askAttempts = new(StringComparer.Ordinal);
    private byte[]? _roomAd;
    private string? _roomCode;
    private DateTime? _roomExpires;
    private DateTime _lastPeerPrune;
    private bool _running = true;

    public bool Running { get; private set; }

    /// <summary Quando a sala publicada deixa de valer, se houver uma.</summary>
    public DateTime? RoomExpiresAt => _roomExpires;

    public Action? Updated { get; set; }

    public IReadOnlyList<NearbyPeer> Peers => _peers.Values
        .Where(p => DateTime.UtcNow - p.LastSeen < TimeSpan.FromSeconds(30))
        .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
        .ToList();

    private DiscoveryService(ProfileStore store)
    {
        _selfId = store.Profile.Id;
        _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        _socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        _socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Broadcast, true);
        _socket.Bind(new IPEndPoint(IPAddress.Any, Port));

        // Token usado por quem quiser mandar pedido de amizade pelo nicknameanunciado.
        _token = RandomNumberGenerator.GetBytes(16);
        store.AddInviteToken(_token);
        _nickAd = Bytes("FSNICK1", store.Profile.Id, Clean(store.Profile.Nickname),
            store.Profile.AvatarColor, CtrlProto.ControlPort.ToString(), Convert.ToHexString(_token));
    }

    public static DiscoveryService Start(ProfileStore store)
    {
        var service = new DiscoveryService(store);
        try
        {
            service.Running = true;
            _ = Task.Run(service.SendLoopAsync);
            _ = Task.Run(service.ReceiveLoopAsync);
        }
        catch (Exception ex)
        {
            service.Running = false;
            AppLog.Error(ex, "discovery-start");
        }
        return service;
    }

    public void PublishRoom(string code, string invite)
    {
        _roomCode = RoomCode.Normalize(code);
        _roomExpires = DateTime.UtcNow.Add(RoomStore.Ttl);
        _roomAd = Bytes("FSROOM1", _roomCode, invite);
        _rooms[_roomCode] = invite;
        Broadcast(_roomAd);
        Updated?.Invoke();
    }

    public void StopRoom()
    {
        if (_roomCode is not null) _rooms.TryRemove(_roomCode, out _);
        _roomCode = null;
        _roomAd = null;
        _roomExpires = null;
        Updated?.Invoke();
    }

    /// <summary>Limita consultas anônimas de sala por IP (6 caracteres são só um atalho).</summary>
    private bool AllowAsk(string ip)
    {
        lock (_askSync)
        {
            var now = DateTime.UtcNow;
            foreach (var entry in _askAttempts.ToArray())
            {
                entry.Value.RemoveAll(t => now - t > TimeSpan.FromMinutes(1));
                if (entry.Value.Count == 0) _askAttempts.Remove(entry.Key);
            }
            if (!_askAttempts.TryGetValue(ip, out var attempts))
            {
                attempts = new List<DateTime>();
                _askAttempts[ip] = attempts;
            }
            if (attempts.Count >= 12) return false;
            attempts.Add(now);
            return true;
        }
    }

    public string? FindRoom(string? code)
    {
        var normalized = RoomCode.Normalize(code);
        return _rooms.TryGetValue(normalized, out var invite) ? invite : null;
    }

    public void QueryRoom(string code)
    {
        if (!RoomCode.IsValid(code)) return;
        Broadcast(Bytes("FSASK1", RoomCode.Normalize(code)));
    }

    public FriendInvite? FindPeer(string idOrName)
    {
        var query = (idOrName ?? "").Trim();
        if (query.Length == 0) return null;
        var peer = Peers.FirstOrDefault(p =>
            string.Equals(p.Id, query, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(p.Name, query, StringComparison.OrdinalIgnoreCase) ||
            p.Name.Contains(query, StringComparison.OrdinalIgnoreCase));
        if (peer is null) return null;
        return new FriendInvite(peer.Id, peer.Name, peer.Avatar, peer.Port, peer.Endpoints, peer.Token);
    }

    private async Task SendLoopAsync()
    {
        while (_running)
        {
            try
            {
                Broadcast(_nickAd);
                if (_roomAd is not null && _roomExpires is not null && DateTime.UtcNow >= _roomExpires.Value)
                {
                    AppLog.Info("Sala expirada após 30 minutos.", "discovery");
                    StopRoom();
                }
                if (_roomAd is not null) Broadcast(_roomAd);
                if (DateTime.UtcNow - _lastPeerPrune > TimeSpan.FromSeconds(30))
                {
                    _lastPeerPrune = DateTime.UtcNow;
                    foreach (var peer in _peers.Values)
                        if (DateTime.UtcNow - peer.LastSeen > TimeSpan.FromMinutes(2))
                            _peers.TryRemove(peer.Id, out _);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "discovery-send");
            }
            await Task.Delay(3000);
        }
    }

    private async Task ReceiveLoopAsync()
    {
        var buffer = new byte[8192];
        var any = (EndPoint)new IPEndPoint(IPAddress.Any, 0);
        while (_running)
        {
            try
            {
                var received = await _socket.ReceiveFromAsync(buffer, SocketFlags.None, any);
                var text = Encoding.UTF8.GetString(buffer, 0, received.ReceivedBytes);
                Handle(text, (IPEndPoint)received.RemoteEndPoint);
            }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) { await Task.Delay(200); }
            catch (Exception ex) { AppLog.Error(ex, "discovery-recv"); }
        }
    }

    private void Handle(string text, IPEndPoint remote)
    {
        var parts = text.Split('|');
        if (parts.Length == 0) return;

        switch (parts[0])
        {
            case "FSNICK1" when parts.Length >= 6:
                if (string.Equals(parts[1], _selfId, StringComparison.OrdinalIgnoreCase)) return;
                if (!int.TryParse(parts[4], out var port) || port <= 0) return;
                byte[] token;
                try { token = Convert.FromHexString(parts[5]); } catch { return; }
                if (token.Length != 16) return;
                var peer = new NearbyPeer(
                    parts[1],
                    string.IsNullOrWhiteSpace(parts[2]) ? "Amigo" : parts[2][..Math.Min(24, parts[2].Length)],
                    string.IsNullOrWhiteSpace(parts[3]) ? Design.Accent.Name : parts[3],
                    port,
                    new List<(string, int)> { (remote.Address.ToString(), port) },
                    token,
                    DateTime.UtcNow);
                _peers[peer.Id] = peer;
                Updated?.Invoke();
                break;

            case "FSROOM1" when parts.Length >= 3:
                if (!RoomCode.IsValid(parts[1]) || string.IsNullOrWhiteSpace(parts[2])) return;
                _rooms[RoomCode.Normalize(parts[1])] = parts[2];
                Updated?.Invoke();
                break;

            case "FSASK1" when parts.Length >= 2:
                if (_roomAd is not null && RoomCode.IsValid(parts[1]) &&
                    RoomCode.Normalize(parts[1]) == _roomCode &&
                    (_roomExpires is null || DateTime.UtcNow < _roomExpires.Value) &&
                    AllowAsk(remote.Address.ToString()))
                    Broadcast(_roomAd);
                break;
        }
    }

    private void Broadcast(byte[] payload)
    {
        if (!_running) return;
        try
        {
            _socket.SendTo(payload, SocketFlags.None, new IPEndPoint(IPAddress.Broadcast, Port));
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "discovery-broadcast");
        }
    }

    private static byte[] Bytes(params string[] parts) => Encoding.UTF8.GetBytes(string.Join('|', parts));

    private static string Clean(string? value) =>
        (value ?? "Amigo").Replace('|', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();

    public void Dispose()
    {
        _running = false;
        _roomAd = null;
        try { _socket.Close(); } catch { }
    }
}
