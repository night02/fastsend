using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace FastSend.App;

/// <summary>
/// Serviço de controle ponto-a-ponto: pedidos de amizade, pedidos de conexão
/// e entrega do convite de transferência. Não usa servidor nem nuvem.
/// </summary>
internal sealed class FriendService : IDisposable
{
    private readonly ProfileStore _store;
    private readonly LocalProfile _profile;
    private readonly int _port;
    private readonly TcpListener _listener;
    private readonly ConcurrentDictionary<string, byte[]> _secrets = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte[]> _tokens = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, PendingDestination> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<LocalProfile, Task<bool>> _onFriendRequest;
    private readonly Func<LocalProfile, string, Task<ConnectDecision>> _onConnectRequest;
    private readonly Action<string, string, LocalProfile> _onInvite;
    private readonly Func<string, string?>? _roomLookup;
    private readonly object _roomAskSync = new();
    private readonly Dictionary<string, List<DateTime>> _roomAsks = new(StringComparer.Ordinal);
    private bool _running = true;

    private sealed record PendingDestination(string Destination, DateTime ExpiresAt);

    public bool Listening { get; private set; }

    /// <summary>Endereço público/DDNS configurado pelo usuário, se houver.</summary>
    public string? PublicHost { get; set; }

    private FriendService(
        ProfileStore store,
        int port,
        Func<LocalProfile, Task<bool>> onFriendRequest,
        Func<LocalProfile, string, Task<ConnectDecision>> onConnectRequest,
        Action<string, string, LocalProfile> onInvite,
        Func<string, string?>? roomLookup)
    {
        _store = store;
        _profile = store.Profile;
        _port = port;
        _onFriendRequest = onFriendRequest;
        _onConnectRequest = onConnectRequest;
        _onInvite = onInvite;
        _roomLookup = roomLookup;
        _listener = new TcpListener(IPAddress.Any, _port);

        foreach (var contact in _store.Contacts)
            _secrets[CtrlProto.KeyId(contact.Secret)] = contact.Secret;
        foreach (var token in _store.InviteTokens)
            _tokens[CtrlProto.KeyId(token)] = token;
    }

    public static FriendService Start(
        ProfileStore store,
        int port,
        Func<LocalProfile, Task<bool>> onFriendRequest,
        Func<LocalProfile, string, Task<ConnectDecision>> onConnectRequest,
        Action<string, string, LocalProfile> onInvite,
        Func<string, string?>? roomLookup = null)
    {
        var service = new FriendService(store, port, onFriendRequest, onConnectRequest, onInvite, roomLookup);
        try
        {
            service._listener.Start();
            service.Listening = true;
            _ = Task.Run(service.AcceptLoopAsync);
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "friend-listener");
        }
        return service;
    }

    private async Task AcceptLoopAsync()
    {
        while (_running)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync();
            }
            catch
            {
                break;
            }
            _ = Task.Run(() => HandleAsync(client));
        }
    }

    private byte[]? Resolve(string keyId)
    {
        if (_tokens.TryGetValue(keyId, out var token)) return token;
        var liveToken = _store.InviteTokens.FirstOrDefault(t => CtrlProto.KeyId(t) == keyId);
        if (liveToken is not null)
        {
            _tokens[keyId] = liveToken;
            return liveToken;
        }

        if (_secrets.TryGetValue(keyId, out var secret)) return secret;
        var liveSecret = _store.Contacts.Select(c => c.Secret).FirstOrDefault(s => CtrlProto.KeyId(s) == keyId);
        if (liveSecret is not null)
        {
            _secrets[keyId] = liveSecret;
            return liveSecret;
        }
        return null;
    }

    /// <summary>Limita buscas de sala pelo canal de amigos, mesmo sendo criptografado.</summary>
    private bool AllowRoomLookup(string? ip)
    {
        if (string.IsNullOrWhiteSpace(ip)) return false;
        lock (_roomAskSync)
        {
            var now = DateTime.UtcNow;
            foreach (var entry in _roomAsks.ToArray())
            {
                entry.Value.RemoveAll(t => now - t > TimeSpan.FromMinutes(1));
                if (entry.Value.Count == 0) _roomAsks.Remove(entry.Key);
            }
            if (!_roomAsks.TryGetValue(ip, out var attempts))
            {
                attempts = new List<DateTime>();
                _roomAsks[ip] = attempts;
            }
            if (attempts.Count >= 20) return false;
            attempts.Add(now);
            return true;
        }
    }

    private async Task HandleAsync(TcpClient client)
    {
        client.NoDelay = true;
        client.SendBufferSize = 1024 * 1024;
        client.ReceiveBufferSize = 1024 * 1024;
        await using var stream = client.GetStream();
        var reader = new SocketReader(stream);

        try
        {
            string? usedKeyId = null;
            var key = await CtrlProto.ReadHelloAsync(reader, keyId =>
            {
                var root = Resolve(keyId);
                if (root is not null) usedKeyId = keyId;
                return root;
            });
            var msg = await Proto.RecvJsonAsync<CtrlMsg>(reader, key);
            var remoteIp = (client.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString();

            switch (msg.Op)
            {
                case "friend_request":
                    await HandleFriendRequestAsync(stream, key, msg, remoteIp, usedKeyId);
                    break;
                case "connect_request":
                    await HandleConnectRequestAsync(stream, key, msg);
                    break;
                case "transfer_invite":
                    await HandleTransferInviteAsync(stream, key, msg);
                    break;
                case "ping":
                    await ReplyAsync(stream, key, new CtrlMsg
                    {
                        Op = "pong",
                        Ok = true,
                        Id = _profile.Id,
                        Name = _profile.Nickname,
                        LastSeen = DateTime.UtcNow,
                    });
                    break;
                case "room_lookup":
                    var room = !string.IsNullOrWhiteSpace(msg.Code) && AllowRoomLookup(remoteIp)
                        ? _roomLookup?.Invoke(msg.Code)
                        : null;
                    await ReplyAsync(stream, key, new CtrlMsg
                    {
                        Op = "room_reply",
                        Ok = room is not null,
                        Code = msg.Code,
                        Invite = room,
                        Error = room is null ? "Sala não encontrada neste contato." : null,
                    });
                    break;
                default:
                    await ReplyAsync(stream, key, new CtrlMsg { Ok = false, Error = "Operação desconhecida." });
                    break;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "friend-handle");
        }
        finally
        {
            client.Dispose();
        }
    }

    private async Task HandleFriendRequestAsync(
        Stream stream,
        byte[] key,
        CtrlMsg msg,
        string? remoteIp,
        string? inviteKeyId)
    {
        var peer = new LocalProfile(
            msg.Id ?? "",
            string.IsNullOrWhiteSpace(msg.Name) ? "Amigo" : msg.Name.Trim(),
            string.IsNullOrWhiteSpace(msg.Avatar) ? "#6366F1" : msg.Avatar,
            DateTime.UtcNow);

        if (string.IsNullOrWhiteSpace(peer.Id))
        {
            await ReplyAsync(stream, key, new CtrlMsg { Ok = false, Error = "Pedido sem identidade." });
            return;
        }

        if (_store.IsBlocked(peer.Id) || _store.IsBlockedName(peer.Nickname))
        {
            await ReplyAsync(stream, key, new CtrlMsg { Ok = false, Error = "Pedido bloqueado neste PC." });
            return;
        }

        var accepted = await _onFriendRequest(peer);
        if (!accepted)
        {
            await ReplyAsync(stream, key, new CtrlMsg { Ok = false, Error = "Pedido recusado." });
            return;
        }

        var secret = RandomNumberGenerator.GetBytes(16);
        var endpoints = CtrlProto.WithRemote(
            CtrlProto.ParseEndpoints(msg.Endpoints), remoteIp, _port);

        var contact = new Contact(
            peer.Id,
            peer.Nickname,
            peer.AvatarColor,
            endpoints,
            secret,
            DateTime.UtcNow,
            inviteKeyId);

        _store.AddOrUpdate(contact);
        _secrets[CtrlProto.KeyId(secret)] = secret;

        await ReplyAsync(stream, key, new CtrlMsg
        {
            Op = "friend_reply",
            Ok = true,
            Id = _profile.Id,
            Name = _profile.Nickname,
            Avatar = _profile.AvatarColor,
            Endpoints = CtrlProto.SerializeEndpoints(RemoteAccess.BuildEndpoints(_port, PublicHost)),
            Secret = Convert.ToHexString(secret),
        });
    }

    private async Task HandleConnectRequestAsync(Stream stream, byte[] key, CtrlMsg msg)
    {
        var contact = _store.Contacts.FirstOrDefault(c => c.Id == msg.Id);
        if (contact is null)
        {
            await ReplyAsync(stream, key, new CtrlMsg { Ok = false, Error = "Contato não encontrado." });
            return;
        }

        if (contact.Blocked)
        {
            await ReplyAsync(stream, key, new CtrlMsg { Ok = false, Error = "Contato bloqueado neste PC." });
            return;
        }

        var decision = await _onConnectRequest(contact.ToProfile(), msg.Source ?? "arquivo");
        if (!decision.Accepted)
        {
            await ReplyAsync(stream, key, new CtrlMsg { Ok = false, Error = decision.Error });
            return;
        }

        _pending[contact.Id] = new PendingDestination(decision.Destination, DateTime.UtcNow.AddMinutes(15));
        await ReplyAsync(stream, key, new CtrlMsg { Op = "connect_reply", Ok = true });
    }

    private async Task HandleTransferInviteAsync(Stream stream, byte[] key, CtrlMsg msg)
    {
        var contact = _store.Contacts.FirstOrDefault(c => c.Id == msg.Id);
        if (contact is null || contact.Blocked || string.IsNullOrWhiteSpace(msg.Invite))
        {
            await ReplyAsync(stream, key, new CtrlMsg { Ok = false, Error = "Convite inválido." });
            return;
        }

        if (!_pending.TryGetValue(contact.Id, out var pending) || pending.ExpiresAt < DateTime.UtcNow)
        {
            await ReplyAsync(stream, key, new CtrlMsg { Ok = false, Error = "Autorização expirada. Faça o pedido novamente." });
            return;
        }

        _pending.TryRemove(contact.Id, out _);
        _onInvite(msg.Invite, pending.Destination, contact.ToProfile());
        await ReplyAsync(stream, key, new CtrlMsg { Op = "invite_reply", Ok = true });
    }

    public async Task<LocalProfile> SendFriendRequestAsync(FriendInvite invite)
    {
        using var client = await NetHelpers.ConnectAnyAsync(invite.Endpoints);
        client.NoDelay = true;
        await using var stream = client.GetStream();
        var reader = new SocketReader(stream);
        var key = await CtrlProto.WriteHelloAsync(stream, invite.Token);

        await Proto.SendJsonAsync(stream, key, new CtrlMsg
        {
            Op = "friend_request",
            Id = _profile.Id,
            Name = _profile.Nickname,
            Avatar = _profile.AvatarColor,
            Endpoints = CtrlProto.SerializeEndpoints(RemoteAccess.BuildEndpoints(_port, PublicHost)),
        });

        var reply = await Proto.RecvJsonAsync<CtrlMsg>(reader, key);
        if (reply.Ok != true)
            throw new IOException(reply.Error ?? "Pedido de amizade recusado.");

        var secret = Convert.FromHexString(reply.Secret ?? throw new InvalidDataException("Resposta sem chave secreta."));
        var contact = new Contact(
            reply.Id ?? invite.Id,
            string.IsNullOrWhiteSpace(reply.Name) ? "Amigo" : reply.Name,
            string.IsNullOrWhiteSpace(reply.Avatar) ? "#6366F1" : reply.Avatar,
            CtrlProto.ParseEndpoints(reply.Endpoints),
            secret,
            DateTime.UtcNow,
            CtrlProto.KeyId(invite.Token));

        _store.AddOrUpdate(contact);
        _secrets[CtrlProto.KeyId(secret)] = secret;
        return contact.ToProfile();
    }

    public async Task SendConnectRequestAsync(Contact contact, string sourceName)
    {
        using var client = await NetHelpers.ConnectAnyAsync(contact.Endpoints);
        client.NoDelay = true;
        await using var stream = client.GetStream();
        var reader = new SocketReader(stream);
        var key = await CtrlProto.WriteHelloAsync(stream, contact.Secret);

        await Proto.SendJsonAsync(stream, key, new CtrlMsg
        {
            Op = "connect_request",
            Id = _profile.Id,
            Name = _profile.Nickname,
            Source = sourceName,
        });

        var reply = await Proto.RecvJsonAsync<CtrlMsg>(reader, key);
        if (reply.Ok != true)
            throw new IOException(reply.Error ?? "Conexão recusada pelo contato.");
    }

    public async Task SendInviteAsync(Contact contact, string inviteCode)
    {
        using var client = await NetHelpers.ConnectAnyAsync(contact.Endpoints);
        client.NoDelay = true;
        await using var stream = client.GetStream();
        var reader = new SocketReader(stream);
        var key = await CtrlProto.WriteHelloAsync(stream, contact.Secret);

        await Proto.SendJsonAsync(stream, key, new CtrlMsg
        {
            Op = "transfer_invite",
            Id = _profile.Id,
            Name = _profile.Nickname,
            Invite = inviteCode,
        });

        var reply = await Proto.RecvJsonAsync<CtrlMsg>(reader, key);
        if (reply.Ok != true)
            throw new IOException(reply.Error ?? "O contato não recebeu o convite.");
    }

    public async Task<(bool Online, string Message)> PingContactAsync(Contact contact)
    {
        try
        {
            using var client = await NetHelpers.ConnectAnyAsync(contact.Endpoints);
            client.NoDelay = true;
            await using var stream = client.GetStream();
            var reader = new SocketReader(stream);
            var key = await CtrlProto.WriteHelloAsync(stream, contact.Secret);
            await Proto.SendJsonAsync(stream, key, new CtrlMsg { Op = "ping" });
            var reply = await Proto.RecvJsonAsync<CtrlMsg>(reader, key);
            return reply.Op == "pong" && reply.Ok == true
                ? (true, reply.Name ?? contact.Name)
                : (false, reply.Error ?? "Resposta inesperada.");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    /// <summary>Pergunta a um amigo (inclusive via Tailscale) qual é o convite completo de uma sala curta.</summary>
    public async Task<string?> RequestRoomAsync(Contact contact, string code)
    {
        try
        {
            using var client = await NetHelpers.ConnectAnyAsync(contact.Endpoints);
            client.NoDelay = true;
            await using var stream = client.GetStream();
            var reader = new SocketReader(stream);
            var key = await CtrlProto.WriteHelloAsync(stream, contact.Secret);
            await Proto.SendJsonAsync(stream, key, new CtrlMsg { Op = "room_lookup", Code = code });
            var reply = await Proto.RecvJsonAsync<CtrlMsg>(reader, key);
            return reply.Ok == true && !string.IsNullOrWhiteSpace(reply.Invite) ? reply.Invite : null;
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "room-lookup");
            return null;
        }
    }

    public void ForgetContact(Contact contact)
    {
        if (!string.IsNullOrWhiteSpace(contact.InviteKeyId))
            _tokens.TryRemove(contact.InviteKeyId!, out _);
        _secrets.TryRemove(CtrlProto.KeyId(contact.Secret), out _);
        _pending.TryRemove(contact.Id, out _);
    }

    private static async Task ReplyAsync(Stream stream, byte[] key, CtrlMsg reply) =>
        await Proto.SendJsonAsync(stream, key, reply);

    public void Dispose()
    {
        _running = false;
        try { _listener.Stop(); } catch { }
    }
}
