using System.Buffers;
using System.Buffers.Binary;
using System.Net.Quic;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;

namespace FastSend.App;

/// <summary>Abstração mínima de conexão para permitir TCP e QUIC.</summary>
internal sealed class TransportConnection : IDisposable
{
    public Stream Stream { get; }
    public string Kind { get; }
    private readonly object? _owner;

    public TransportConnection(Stream stream, object? owner, string kind)
    {
        Stream = stream;
        _owner = owner;
        Kind = kind;
    }

    public TransportConnection(Stream stream, object? owner = null) : this(stream, owner, "local")
    {
    }

    public void Dispose()
    {
        try { Stream.Dispose(); } catch { }
        try
        {
            if (_owner is IDisposable disposable) disposable.Dispose();
            else if (_owner is IAsyncDisposable asyncDisposable) asyncDisposable.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        catch { }
    }
}

internal static class NetHelpers
{
    public static List<(string Host, int Port)> LocalEndpoints(int port)
    {
        var list = new List<(string, int)>();
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            foreach (var addr in ni.GetIPProperties().UnicastAddresses)
            {
                if (addr.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                    !IPAddress.IsLoopback(addr.Address))
                {
                    list.Add((addr.Address.ToString(), port));
                }
            }
        }
        if (list.Count == 0) list.Add(("127.0.0.1", port));
        return list.Distinct().Take(8).ToList();
    }

    public static bool IsQuicSupported => QuicListener.IsSupported;

    public static async Task<TransportConnection> ConnectTcpAsync(string host, int port, CancellationToken ct)
    {
        var client = new TcpClient();
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(2.5));
            await client.ConnectAsync(host, port, cts.Token);
            client.NoDelay = true;
            client.SendBufferSize = 4 * 1024 * 1024;
            client.ReceiveBufferSize = 4 * 1024 * 1024;
            return new TransportConnection(client.GetStream(), client, "tcp");
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    public static async Task<TransportConnection> ConnectAnyTcpAsync(
        IEnumerable<(string Host, int Port)> endpoints,
        CancellationToken ct)
    {
        Exception? last = null;
        foreach (var ep in endpoints)
        {
            try
            {
                return await ConnectTcpAsync(ep.Host, ep.Port, ct);
            }
            catch (Exception ex)
            {
                last = ex;
            }
        }
        throw last ?? new IOException("Nenhum endereço do convite respondeu.");
    }

    private static async Task<IPAddress> ResolveHostAsync(string host, CancellationToken ct)
    {
        if (IPAddress.TryParse(host, out var ip)) return ip;
        var addresses = await Dns.GetHostAddressesAsync(host, ct);
        var ipv4 = addresses.FirstOrDefault(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
        return ipv4 ?? throw new IOException("Não foi possível resolver o host.");
    }

    public static async Task<TransportConnection> ConnectQuicAsync(string host, int port, CancellationToken ct)
    {
        if (!IsQuicSupported) throw new NotSupportedException("QUIC indisponível neste sistema.");
        var ip = await ResolveHostAsync(host, ct);
        var options = new QuicClientConnectionOptions
        {
            RemoteEndPoint = new IPEndPoint(ip, port),
            DefaultStreamErrorCode = 0,
            DefaultCloseErrorCode = 0,
            ClientAuthenticationOptions = new SslClientAuthenticationOptions
            {
                ApplicationProtocols = new List<SslApplicationProtocol> { new("fastsend") },
                RemoteCertificateValidationCallback = (_, _, _, _) => true,
            },
        };
        var connection = await QuicConnection.ConnectAsync(options, ct);
        var stream = await connection.OpenOutboundStreamAsync(QuicStreamType.Bidirectional, ct);
        return new TransportConnection(stream, connection, "quic");
    }

    public static async Task<TransportConnection> ConnectAnyQuicAsync(
        IEnumerable<(string Host, int Port)> endpoints,
        CancellationToken ct)
    {
        if (!IsQuicSupported) throw new NotSupportedException("QUIC indisponível neste sistema.");
        Exception? last = null;
        foreach (var ep in endpoints)
        {
            try
            {
                return await ConnectQuicAsync(ep.Host, ep.Port, ct);
            }
            catch (Exception ex)
            {
                last = ex;
            }
        }
        throw last ?? new IOException("Nenhum endereço QUIC respondeu.");
    }

    public static async Task<TcpClient> ConnectAnyAsync(
        IEnumerable<(string Host, int Port)> endpoints,
        CancellationToken ct = default)
    {
        Exception? last = null;
        foreach (var ep in endpoints)
        {
            try
            {
                var client = new TcpClient();
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(2.5));
                await client.ConnectAsync(ep.Host, ep.Port, cts.Token);
                client.NoDelay = true;
                client.SendBufferSize = 4 * 1024 * 1024;
                client.ReceiveBufferSize = 4 * 1024 * 1024;
                return client;
            }
            catch (Exception ex)
            {
                last = ex;
            }
        }
        throw last ?? new IOException("Nenhum endereço do convite respondeu.");
    }

    public static async Task<TransportConnection> ConnectAnyTransportAsync(
        IEnumerable<(string Host, int Port)> endpoints,
        CancellationToken ct = default)
    {
        if (IsQuicSupported)
        {
            try
            {
                return await ConnectAnyQuicAsync(endpoints, ct);
            }
            catch
            {
                // Fallback TCP.
            }
        }
        var tcp = new List<(string Host, int Port)>(endpoints);
        foreach (var ep in tcp)
        {
            try
            {
                return await ConnectTcpAsync(ep.Host, ep.Port, ct);
            }
            catch
            {
                // Tenta o próximo endpoint.
            }
        }
        throw new IOException("Nenhum endereço do convite respondeu.");
    }

    public static async Task<List<(string Host, int Port)>> DiscoverStunAsync(
        string stunServer,
        TimeSpan timeout,
        CancellationToken ct)
    {
        var parts = stunServer.Split(':', 2);
        var host = parts[0];
        var port = parts.Length > 1 && int.TryParse(parts[1], out var p) && p > 0 ? p : 3478;
        var addresses = await Dns.GetHostAddressesAsync(host, ct);
        var serverIp = addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)
            ?? throw new IOException("STUN não resolveu para IPv4.");
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
        var serverEndpoint = new IPEndPoint(serverIp, port);

        // Binding request RFC 5389: tipo 0x0001, cookie mágico e ID de transação.
        var request = new byte[20];
        request[0] = 0x00;
        request[1] = 0x01;
        BinaryPrimitives.WriteUInt32BigEndian(request.AsSpan(4, 4), 0x2112A442);
        RandomNumberGenerator.Fill(request.AsSpan(8, 12));
        await udp.SendAsync(request, serverEndpoint, ct);

        using var receiveCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        receiveCts.CancelAfter(timeout);
        var received = await udp.ReceiveAsync(receiveCts.Token);
        var buffer = received.Buffer;
        if (buffer.Length < 20 ||
            BinaryPrimitives.ReadUInt16BigEndian(buffer.AsSpan(0, 2)) != 0x0101 ||
            BinaryPrimitives.ReadUInt32BigEndian(buffer.AsSpan(4, 4)) != 0x2112A442 ||
            !buffer.AsSpan(8, 12).SequenceEqual(request.AsSpan(8, 12)))
            throw new InvalidOperationException("STUN respondeu com Binding inválido.");

        var declared = BinaryPrimitives.ReadUInt16BigEndian(buffer.AsSpan(2, 2));
        var end = Math.Min(buffer.Length, 20 + declared);
        var pos = 20;
        while (pos + 4 <= end)
        {
            var type = BinaryPrimitives.ReadUInt16BigEndian(buffer.AsSpan(pos, 2));
            var attrLen = BinaryPrimitives.ReadUInt16BigEndian(buffer.AsSpan(pos + 2, 2));
            var value = buffer.AsSpan(pos + 4, Math.Min(attrLen, end - pos - 4));
            pos += 4 + (attrLen + 3) / 4 * 4;
            if (value.Length < 8 || value[0] != 0x00 || value[1] != 0x01) continue;

            var mappedPort = BinaryPrimitives.ReadUInt16BigEndian(value.Slice(2, 2));
            var mappedIp = new byte[4];
            if (type == 0x0020) // XOR-MAPPED-ADDRESS
            {
                mappedPort ^= 0x2112;
                ReadOnlySpan<byte> cookie = stackalloc byte[] { 0x21, 0x12, 0xA4, 0x42 };
                for (var i = 0; i < 4; i++) mappedIp[i] = (byte)(value[4 + i] ^ cookie[i]);
            }
            else if (type == 0x0001) // MAPPED-ADDRESS
            {
                value.Slice(4, 4).CopyTo(mappedIp);
            }
            else continue;

            return new List<(string Host, int Port)> { (new IPAddress(mappedIp).ToString(), mappedPort) };
        }
        throw new InvalidOperationException("STUN não devolveu endereço mapeado.");
    }
}

/// <summary>Limitador simples de vazão para o host, em bytes por segundo.</summary>
internal sealed class RateLimiter
{
    private readonly object _gate = new();
    private readonly long _bytesPerSecond;
    private double _tokens;
    private DateTime _last = DateTime.UtcNow;

    public RateLimiter(long bytesPerSecond)
    {
        _bytesPerSecond = Math.Max(0, bytesPerSecond);
        _tokens = _bytesPerSecond * 2d;
    }

    public async Task WaitAsync(int bytes)
    {
        if (_bytesPerSecond <= 0 || bytes <= 0) return;

        while (true)
        {
            double delayMs;
            lock (_gate)
            {
                var now = DateTime.UtcNow;
                _tokens = Math.Min(1_073_741_824d, _tokens + (now - _last).TotalSeconds * _bytesPerSecond);
                _last = now;
                if (_tokens >= bytes)
                {
                    _tokens -= bytes;
                    return;
                }
                delayMs = (bytes - _tokens) * 1000d / _bytesPerSecond;
            }
            await Task.Delay(TimeSpan.FromMilliseconds(Math.Clamp(delayMs, 1, 1000)));
        }
    }
}

/// <summary>Barreira cooperativa para pausar/retomar/cancelar transferências ativas.</summary>
internal sealed class TransferGate
{
    private readonly object _sync = new();
    private TaskCompletionSource? _resume;
    private CancellationTokenSource _cancel = new();

    public bool Paused
    {
        get { lock (_sync) return _resume is not null; }
    }

    public bool Canceled
    {
        get { lock (_sync) return _cancel.IsCancellationRequested; }
    }

    public CancellationToken Token
    {
        get { lock (_sync) return _cancel.Token; }
    }

    public void Pause()
    {
        lock (_sync)
        {
            if (_cancel.IsCancellationRequested) return;
            _resume ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    public void Resume()
    {
        TaskCompletionSource? waiting;
        lock (_sync)
        {
            waiting = _resume;
            _resume = null;
        }
        waiting?.TrySetResult();
    }

    /// <summary>Cancela a transferência e acorda quem estiver aguardando a pausa.</summary>
    public void Cancel()
    {
        TaskCompletionSource? waiting;
        CancellationToken token;
        lock (_sync)
        {
            waiting = _resume;
            _resume = null;
            if (!_cancel.IsCancellationRequested) _cancel.Cancel();
            token = _cancel.Token;
        }
        waiting?.TrySetCanceled(token);
    }

    /// <summary>Prepara a barreira para a próxima transferência.</summary>
    public void Reset()
    {
        lock (_sync)
        {
            _resume = null;
            if (!_cancel.IsCancellationRequested) _cancel.Dispose();
            _cancel = new CancellationTokenSource();
        }
    }

    public async Task WaitAsync()
    {
        Task? wait;
        CancellationToken token;
        lock (_sync)
        {
            token = _cancel.Token;
            wait = _resume?.Task;
        }
        token.ThrowIfCancellationRequested();
        if (wait is not null) await wait.WaitAsync(token);
        token.ThrowIfCancellationRequested();
    }
}

internal sealed class Sender : IDisposable
{
    private readonly TcpListener _tcpListener;
    private QuicListener? _quicListener;
    private readonly byte[] _root;
    private readonly byte[] _fid;
    private readonly Archive _archive;
    private readonly Task<string> _hashTask;
    private readonly int _chunkSize;
    private long _chunks;
    private int _preferredChunkSize;
    private readonly Action<TransferStatus> _update;
    private readonly RateLimiter _limiter;
    private readonly TransferGate? _gate;
    private readonly DateTime _started = DateTime.UtcNow;
    private string _transport = "—";
    private readonly SemaphoreSlim _manifestLock = new(1, 1);
    private Msg? _manifest;
    private int _connections;
    private readonly FileProgressTracker _progress;
    private bool _running = true;

    private readonly string? _relayUrl;
    private readonly string? _relaySession;
    private Task? _relayTask;

    private Sender(
        Archive archive,
        int port,
        byte[] root,
        int chunkMb,
        Action<TransferStatus> update,
        long bytesPerSecond,
        TransferGate? gate,
        string? relayUrl = null,
        string? relaySession = null)
    {
        _root = root;
        _fid = Proto.FileId(root);
        _archive = archive;
        _hashTask = Task.Run(() => _archive.ComputeSha256Async());
        _chunkSize = Math.Max(1, chunkMb) * 1024 * 1024;
        _chunks = Math.Max(1, (_archive.TotalSize + _chunkSize - 1) / _chunkSize);
        _update = update;
        _limiter = new RateLimiter(bytesPerSecond);
        _gate = gate;
        _progress = new FileProgressTracker(_archive.Files, _chunkSize, _archive.TotalSize);
        _tcpListener = new TcpListener(IPAddress.Any, port);
        _relayUrl = string.IsNullOrWhiteSpace(relayUrl) ? null : relayUrl.Trim();
        _relaySession = string.IsNullOrWhiteSpace(relaySession) ? null : relaySession.Trim();
    }

    public static Task<Sender> StartAsync(
        string source,
        int port,
        byte[] root,
        int chunkMb,
        Action<TransferStatus> update,
        long bytesPerSecond = 0,
        TransferGate? gate = null,
        string? relayUrl = null,
        string? relaySession = null) =>
        StartAsync(Archive.FromSource(source), port, root, chunkMb, update, bytesPerSecond, gate, relayUrl, relaySession);

    /// <summary>Hospeda um conjunto de arquivos/pastas já montado no Archive.</summary>
    public static async Task<Sender> StartAsync(
        Archive archive,
        int port,
        byte[] root,
        int chunkMb,
        Action<TransferStatus> update,
        long bytesPerSecond = 0,
        TransferGate? gate = null,
        string? relayUrl = null,
        string? relaySession = null)
    {
        var sender = new Sender(archive, port, root, chunkMb, update, bytesPerSecond, gate, relayUrl, relaySession);
        sender._tcpListener.Start();
        if (NetHelpers.IsQuicSupported)
        {
            try
            {
                sender._quicListener = await CreateQuicListenerAsync(port);
                _ = Task.Run(sender.AcceptQuicLoopAsync);
            }
            catch
            {
                sender._quicListener = null;
            }
        }
        sender.Publish(string.IsNullOrWhiteSpace(relaySession) ? "esperando receptor" : "esperando receptor (direto/relay)");
        _ = Task.Run(sender.AcceptTcpLoopAsync);
        if (!string.IsNullOrWhiteSpace(relayUrl) && !string.IsNullOrWhiteSpace(relaySession))
            sender._relayTask = Task.Run(sender.AcceptRelayLoopAsync);
        await Task.CompletedTask;
        return sender;
    }

    private static async Task<QuicListener> CreateQuicListenerAsync(int port)
    {
        var cert = CreateSelfSignedCertificate();
        var options = new QuicListenerOptions
        {
            ListenEndPoint = new IPEndPoint(IPAddress.Any, port),
            ApplicationProtocols = new List<SslApplicationProtocol> { new("fastsend") },
            ConnectionOptionsCallback = (_, _, _) => ValueTask.FromResult(new QuicServerConnectionOptions
            {
                DefaultStreamErrorCode = 0,
                DefaultCloseErrorCode = 0,
                ServerAuthenticationOptions = new SslServerAuthenticationOptions
                {
                    ApplicationProtocols = new List<SslApplicationProtocol> { new("fastsend") },
                    ServerCertificate = cert,
                },
            }),
        };
        return await QuicListener.ListenAsync(options);
    }

    private static X509Certificate2 CreateSelfSignedCertificate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=FastSend", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(365));
    }

    private async Task AcceptTcpLoopAsync()
    {
        var token = _gate?.Token ?? CancellationToken.None;
        while (_running)
        {
            TcpClient client;
            try
            {
                token.ThrowIfCancellationRequested();
                client = await _tcpListener.AcceptTcpClientAsync().WaitAsync(token);
            }
            catch (OperationCanceledException)
            {
                Publish("cancelado");
                break;
            }
            catch
            {
                break;
            }
            _ = Task.Run(() => HandleConnectionAsync(new TransportConnection(client.GetStream(), client, "tcp")));
        }
    }

    private async Task AcceptQuicLoopAsync()
    {
        if (_quicListener is null) return;
        var token = _gate?.Token ?? CancellationToken.None;
        while (_running)
        {
            QuicConnection connection;
            try
            {
                token.ThrowIfCancellationRequested();
                connection = await _quicListener.AcceptConnectionAsync(token);
            }
            catch (OperationCanceledException)
            {
                Publish("cancelado");
                break;
            }
            catch
            {
                break;
            }

            _ = Task.Run(async () =>
            {
                try
                {
                    await using var owned = connection;
                    var stream = await connection.AcceptInboundStreamAsync(token);
                    await HandleConnectionAsync(new TransportConnection(stream, connection, "quic"));
                }
                catch
                {
                    // Conexão QUIC recusada ou encerrada.
                }
            });
        }
    }

    private async Task AcceptRelayLoopAsync()
    {
        var token = _gate?.Token ?? CancellationToken.None;
        while (_running && !string.IsNullOrWhiteSpace(_relayUrl) && !string.IsNullOrWhiteSpace(_relaySession))
        {
            try
            {
                token.ThrowIfCancellationRequested();
                var relayConn = await RelayClient.ConnectAndPairAsync(_relayUrl!, _relaySession!, "sender", token);
                await HandleConnectionAsync(relayConn);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                if (!_running || token.IsCancellationRequested) break;
                AppLog.Error(ex, "relay-sender");
                try { await Task.Delay(2000, token); } catch { break; }
            }
        }
    }

    private async Task HandleConnectionAsync(TransportConnection connection)
    {
        using var ownedConnection = connection;
        var stream = connection.Stream;
        var reader = new SocketReader(stream);
        using var archiveReader = _archive.OpenReader();
        var connected = false;
        var token = _gate?.Token ?? CancellationToken.None;
        _transport = connection.Kind;

        try
        {
            var key = await Proto.HandshakeServerAsync(reader, _root).WaitAsync(token);
            connected = true;
            Interlocked.Increment(ref _connections);
            Publish("enviando");

            while (true)
            {
                token.ThrowIfCancellationRequested();
                var msg = await Proto.RecvJsonAsync<Msg>(reader, key).WaitAsync(token);
                if (msg.Op == "manifest")
                {
                    if (msg.PreferredChunk > 0 && _preferredChunkSize == 0)
                    {
                        _preferredChunkSize = Math.Clamp(msg.PreferredChunk, 8 * 1024 * 1024, 64 * 1024 * 1024);
                        _chunks = Math.Max(1, (_archive.TotalSize + _preferredChunkSize - 1) / _preferredChunkSize);
                    }
                    var effectiveChunkSize = _preferredChunkSize > 0 ? _preferredChunkSize : _chunkSize;
                    var manifest = await GetManifestAsync(msg.Pv, effectiveChunkSize).WaitAsync(token);
                    await Proto.SendJsonAsync(stream, key, manifest).WaitAsync(token);
                }
                else if (msg.Op == "hash")
                {
                    var sha = await _hashTask.WaitAsync(token);
                    await Proto.SendJsonAsync(stream, key, new Msg { Ok = true, Sha256 = sha }).WaitAsync(token);
                }
                else if (msg.Op == "chunk")
                {
                    var i = msg.I;
                    if (i < 0 || i >= _chunks)
                    {
                        await Proto.SendJsonAsync(stream, key, new Msg { Ok = false, Error = "índice inválido" });
                        continue;
                    }

                    if (_gate is not null) await _gate.WaitAsync();
                    var effectiveChunkSize = _preferredChunkSize > 0 ? _preferredChunkSize : _chunkSize;
                    var offset = i * effectiveChunkSize;
                    var length = (int)Math.Min(effectiveChunkSize, _archive.TotalSize - offset);
                    var buffer = ArrayPool<byte>.Shared.Rent(Math.Max(1, length));
                    try
                    {
                        var read = await archiveReader.ReadAtAsync(offset, buffer, length);
                        await _limiter.WaitAsync(read);
                        await Proto.WriteFrameAsync(
                            stream,
                            key,
                            Proto.MakeChunk(i, buffer, read),
                            Proto.ChunkAad(_fid, i)).WaitAsync(token);

                        _progress.Mark(i, read);
                        Publish("enviando");
                    }
                    finally
                    {
                        ArrayPool<byte>.Shared.Return(buffer);
                    }
                }
                else if (msg.Op == "close")
                {
                    break;
                }
                else
                {
                    await Proto.SendJsonAsync(stream, key, new Msg { Ok = false, Error = "op desconhecida" });
                }
            }
        }
        catch
        {
            // Cliente desconectou; é normal durante retomadas.
        }
        finally
        {
            if (connected)
            {
                Interlocked.Decrement(ref _connections);
                Publish(_gate?.Canceled == true ? "cancelado" : "esperando receptor");
            }
            // ownedConnection é descartado no finally implícito do using.
        }
    }

    private async Task<Msg> GetManifestAsync(int pv, int chunkSize)
    {
        if (pv < 2)
        {
            var sha = await _hashTask;
            await _manifestLock.WaitAsync();
            try
            {
                if (_manifest is null) _manifest = _archive.ToManifest(_archive.DisplayName, chunkSize, _chunks, sha);
                else if (string.IsNullOrWhiteSpace(_manifest.Sha256)) _manifest.Sha256 = sha;
                return _manifest;
            }
            finally { _manifestLock.Release(); }
        }

        if (_hashTask.IsCompletedSuccessfully)
        {
            var sha = _hashTask.Result;
            await _manifestLock.WaitAsync();
            try
            {
                if (_manifest is null) _manifest = _archive.ToManifest(_archive.DisplayName, chunkSize, _chunks, sha);
                else if (string.IsNullOrWhiteSpace(_manifest.Sha256)) _manifest.Sha256 = sha;
                return _manifest;
            }
            finally { _manifestLock.Release(); }
        }

        // Hash ainda não pronto: devolve manifesto sem SHA-256 para permitir
        // início imediato da transferência (compatível com clientes v2).
        return _archive.ToManifest(_archive.DisplayName, _chunkSize, _chunks, string.Empty);
    }

    private void Publish(string text)
    {
        var status = new TransferStatus
        {
            Mode = "send",
            FileName = _archive.DisplayName,
            Text = text,
            Total = _archive.TotalSize,
            Done = _progress.UniqueBytes,
            Connections = Volatile.Read(ref _connections),
            ChunksTotal = _chunks,
            StartedAt = _started,
            Transport = _transport,
        };
        _progress.ApplyTo(status, _archive.DisplayName);
        _update(status);
    }

    public void Dispose()
    {
        _running = false;
        try { _tcpListener.Stop(); } catch { }
        if (_quicListener is not null) { _ = _quicListener.DisposeAsync(); }
        _quicListener = null;
        _manifestLock.Dispose();
    }
}

internal sealed class Scheduler
{
    private readonly object _gate = new();
    private readonly long _total;
    private readonly HashSet<long> _completed;
    private readonly HashSet<long> _inflight = new();
    private long _next;

    public Scheduler(long total, IEnumerable<long> completed)
    {
        _total = total;
        _completed = new HashSet<long>(completed);
    }

    public long Take()
    {
        lock (_gate)
        {
            while (_next < _total)
            {
                var i = _next++;
                if (!_completed.Contains(i))
                {
                    _inflight.Add(i);
                    return i;
                }
            }
            return -1;
        }
    }

    public void Done(long i)
    {
        lock (_gate)
        {
            _inflight.Remove(i);
            _completed.Add(i);
        }
    }

    public void Fail(long i)
    {
        lock (_gate)
        {
            _inflight.Remove(i);
            _completed.Remove(i);
            _next = Math.Min(_next, i);
        }
    }

    public HashSet<long> Snapshot()
    {
        lock (_gate) return new HashSet<long>(_completed);
    }

    public long[] FailInflight()
    {
        lock (_gate)
        {
            var items = _inflight.ToArray();
            foreach (var i in items) _completed.Remove(i);
            _inflight.Clear();
            if (items.Length > 0) _next = Math.Min(_next, items.Min());
            return items;
        }
    }

    public long Remaining
    {
        get { lock (_gate) return _total - _completed.Count; }
    }
}

internal static class Receiver
{
    public static async Task RunAsync(
        Invite invite,
        string destination,
        int workers,
        bool force,
        Action<TransferStatus> update,
        TransferGate? gate = null,
        string? relayUrl = null,
        string? stunServer = null)
    {
        var started = DateTime.UtcNow;
        var token = gate?.Token ?? CancellationToken.None;
        token.ThrowIfCancellationRequested();
        var transport = "—";
        var rttMs = -1.0;

        stunServer = string.IsNullOrWhiteSpace(stunServer) ? "stun.l.google.com:19302" : stunServer.Trim();
        relayUrl = string.IsNullOrWhiteSpace(relayUrl) ? invite.RelayUrl : relayUrl.Trim();
        var relaySession = invite.RelaySession;
        var preferredChunk = 32 * 1024 * 1024;
        try
        {
            var probeResult = await ConnectionManager.ConnectAsync(invite.Endpoints, TimeSpan.FromSeconds(2.5), stunServer, relayUrl, relaySession, token);
            if (probeResult.Ok)
            {
                var rtt = probeResult.Rtt ?? TimeSpan.FromMilliseconds(0);
                preferredChunk = (int)(rtt.TotalMilliseconds) < 10000
                    ? 16 * 1024 * 1024
                    : (int)(rtt.TotalMilliseconds) < 50000 ? 32 * 1024 * 1024 : 64 * 1024 * 1024;
                probeResult.Connection?.Dispose();
            }
        }
        catch
        {
            // Mantém padrão.
        }

        var manifest = await FetchManifestAsync(invite, preferredChunk, stunServer, relayUrl, relaySession, token).WaitAsync(token);
        if (manifest.Ok == false) throw new IOException(manifest.Error ?? "Falha no manifesto.");

        var chunkSize = manifest.ChunkSize > 0 ? manifest.ChunkSize : 16 * 1024 * 1024;
        var expectedHash = manifest.Sha256 ?? string.Empty;
        var total = Math.Max(0, manifest.Size);
        var chunks = Math.Max(1, manifest.Chunks);
        var fid = Proto.FileId(invite.Key);
        var dest = Path.GetFullPath(destination);
        var partRoot = dest + ".part";
        var statePath = partRoot + ".fastsend-state.json";
        var isFolder = manifest.Files is not null;

        var saved = LoadState(statePath, fid, manifest);
        var partExists = Directory.Exists(partRoot) || File.Exists(partRoot);
        Archive archive;

        if (saved != null && partExists)
        {
            archive = Archive.FromPart(destination, manifest.Files, total, partRoot);
        }
        else
        {
            (archive, partRoot) = await Archive.PrepareOutputAsync(destination, manifest.Files, total, force);
            statePath = partRoot + ".fastsend-state.json";
            if (File.Exists(statePath)) File.Delete(statePath);
            saved = new HashSet<long>();
        }

        var scheduler = new Scheduler(chunks, saved);
        var progress = new FileProgressTracker(archive.Files, chunkSize, total);
        foreach (var i in saved)
        {
            var offset = i * chunkSize;
            progress.Mark(i, (int)Math.Min(chunkSize, Math.Max(0, total - offset)));
        }
        var downloaded = 0L;
        var connections = 0;
        var failures = 0;
        var stateLock = new object();

        void Publish(string text)
        {
            var status = new TransferStatus
            {
                Mode = "recv",
                FileName = manifest.Name ?? manifest.Files?.FirstOrDefault()?.P ?? "arquivo",
                Text = text,
                Total = total,
                Done = Interlocked.Read(ref downloaded),
                Connections = Volatile.Read(ref connections),
                ChunksDone = scheduler.Snapshot().Count,
                ChunksTotal = chunks,
                StartedAt = started,
                Transport = transport,
                RttMs = rttMs,
            };
            progress.ApplyTo(status, status.FileName);
            update(status);
        }

        void Save() => SaveState(statePath, fid, manifest, scheduler.Snapshot());

        Publish(saved.Count > 0 ? "retomando" : "conectando");

        async Task WorkerAsync()
        {
            while (scheduler.Remaining > 0)
            {
                token.ThrowIfCancellationRequested();
                if (gate is not null) await gate.WaitAsync();
                TransportConnection? connection = null;
                var connected = false;
                var inFlight = new List<long>();
                try
                {
                    var connectResult = await ConnectionManager.ConnectAsync(invite.Endpoints, TimeSpan.FromSeconds(2.5), stunServer, relayUrl, relaySession, token);
                    connection = connectResult.Ok ? connectResult.Connection : null;
                    if (connection is null) throw new IOException(connectResult.Error ?? "Sem caminho de conexão disponível.");
                    transport = connectResult.TransportKind;
                    rttMs = (double)(connectResult.Rtt ?? TimeSpan.FromMilliseconds(0)).TotalMilliseconds;
                    var stream = connection.Stream;
                    var reader = new SocketReader(stream);
                    var key = await Proto.HandshakeClientAsync(stream, invite.Key).WaitAsync(token);
                    connected = true;
                    Interlocked.Increment(ref connections);
                    Publish("baixando");

                    using var writer = archive.OpenWriter();
                    var savedCount = 0;
                    const int pipelineDepth = 16;

                    while (scheduler.Remaining > 0 || inFlight.Count > 0)
                    {
                        while (inFlight.Count < pipelineDepth && scheduler.Remaining > 0)
                        {
                            var i = scheduler.Take();
                            if (i < 0) break;
                            if (gate is not null) await gate.WaitAsync();
                            await Proto.SendJsonAsync(stream, key, new Msg { Op = "chunk", I = i }).WaitAsync(token);
                            inFlight.Add(i);
                        }
                        if (inFlight.Count == 0) break;

                        token.ThrowIfCancellationRequested();
                        var expected = inFlight[0];
                        var pt = await Proto.ReadFrameAsync(reader, key, Proto.ChunkAad(fid, expected)).WaitAsync(token);
                        var (index, data) = Proto.ParseChunk(pt);
                        if (index != expected)
                            throw new InvalidDataException("Servidor respondeu outro chunk.");

                        inFlight.RemoveAt(0);
                        await writer.WriteAtAsync(index * chunkSize, data, data.Length).WaitAsync(token);
                        await writer.FlushAsync().WaitAsync(token);
                        scheduler.Done(index);
                        progress.Mark(index, data.Length);

                        Interlocked.Add(ref downloaded, data.Length);
                        Publish("baixando");

                        savedCount++;
                        if (savedCount % 2 == 0 || (scheduler.Remaining == 0 && inFlight.Count == 0))
                        {
                            lock (stateLock) Save();
                        }
                    }

                    Interlocked.Decrement(ref connections);
                    connection?.Dispose();
                    return;
                }
                catch
                {
                    connection?.Dispose();
                    if (connected) Interlocked.Decrement(ref connections);
                    if (token.IsCancellationRequested) throw new OperationCanceledException(token);
                    foreach (var i in inFlight) scheduler.Fail(i);
                    inFlight.Clear();
                    failures++;
                    Publish($"reconectando ({failures})");
                    if (failures > 200) throw;
                    await Task.Delay(Math.Min(3000, 250 * failures)).WaitAsync(token);
                }
            }
        }

        try
        {
            var maxWorkers = Math.Max(1, workers);
            var workerTasks = new List<Task>();
            var activeWorkers = 0;
            void Spawn() { workerTasks.Add(WorkerAsync()); activeWorkers++; }
            var initial = Math.Min(2, maxWorkers);
            for (var i = 0; i < initial; i++) Spawn();

            long lastBytes = Interlocked.Read(ref downloaded);
            var lastTime = DateTime.UtcNow;
            double best = 0;
            while (workerTasks.Any(t => !t.IsCompleted) && scheduler.Remaining > 0 && !token.IsCancellationRequested)
            {
                try { await Task.Delay(2000, token); } catch (OperationCanceledException) { break; }
                if (token.IsCancellationRequested) break;
                if (scheduler.Remaining <= 0) break;
                var now = DateTime.UtcNow;
                var dt = (now - lastTime).TotalSeconds;
                if (dt > 0)
                {
                    var tp = (Interlocked.Read(ref downloaded) - lastBytes) / 1024d / 1024d / dt;
                    if (tp > best * 1.1 && activeWorkers < maxWorkers) Spawn();
                    best = Math.Max(best, tp);
                }
                lastBytes = Interlocked.Read(ref downloaded);
                lastTime = now;
            }
            await Task.WhenAll(workerTasks);

            Publish("verificando integridade");
            if (string.IsNullOrWhiteSpace(expectedHash))
                expectedHash = await FetchHashAsync(invite, stunServer, relayUrl, relaySession, token);
            var hash = await archive.ComputeSha256Async();
            if (!string.Equals(hash, expectedHash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Hash final divergente. Baixe novamente.");

            Archive.Finalize(archive, destination, isFolder);
            if (File.Exists(statePath)) File.Delete(statePath);
            Publish("concluído");
        }
        catch (OperationCanceledException)
        {
            Publish("cancelado");
            throw;
        }
        catch (Exception ex)
        {
            var status = new TransferStatus
            {
                Mode = "recv",
                FileName = manifest.Name ?? "arquivo",
                Text = "erro",
                Total = total,
                Done = Interlocked.Read(ref downloaded),
                Connections = Volatile.Read(ref connections),
                ChunksDone = scheduler.Snapshot().Count,
                ChunksTotal = chunks,
                StartedAt = started,
                Error = ex.Message,
                Transport = transport,
                RttMs = rttMs,
            };
            progress.ApplyTo(status, status.FileName);
            update(status);
            throw;
        }
    }

    private static async Task<TransportConnection> ConnectForControlAsync(Invite invite, string? stunServer, string? relayUrl, string? relaySession, CancellationToken token)
    {
        var result = await ConnectionManager.ConnectAsync(invite.Endpoints, TimeSpan.FromSeconds(5), stunServer, relayUrl, relaySession, token);
        if (result.Ok && result.Connection is not null) return result.Connection;
        throw new IOException(result.Error ?? "Sem caminho de conexão disponível.");
    }

    private static async Task<Msg> FetchManifestAsync(Invite invite, int preferredChunk, string? stunServer, string? relayUrl, string? relaySession, CancellationToken token)
    {
        using var connection = await ConnectForControlAsync(invite, stunServer, relayUrl, relaySession, token);
        var stream = connection.Stream;
        var reader = new SocketReader(stream);
        var key = await Proto.HandshakeClientAsync(stream, invite.Key).WaitAsync(token);
        await Proto.SendJsonAsync(stream, key, new Msg { Op = "manifest", Pv = 2, PreferredChunk = preferredChunk }).WaitAsync(token);
        return await Proto.RecvJsonAsync<Msg>(reader, key).WaitAsync(token);
    }

    private static async Task<string> FetchHashAsync(Invite invite, string? stunServer, string? relayUrl, string? relaySession, CancellationToken token)
    {
        using var connection = await ConnectForControlAsync(invite, stunServer, relayUrl, relaySession, token);
        var stream = connection.Stream;
        var reader = new SocketReader(stream);
        var key = await Proto.HandshakeClientAsync(stream, invite.Key).WaitAsync(token);
        await Proto.SendJsonAsync(stream, key, new Msg { Op = "hash" }).WaitAsync(token);
        var msg = await Proto.RecvJsonAsync<Msg>(reader, key).WaitAsync(token);
        if (msg.Ok != true || string.IsNullOrWhiteSpace(msg.Sha256))
            throw new InvalidDataException("Hash final não disponível no host.");
        return msg.Sha256!;
    }

    private static HashSet<long>? LoadState(string path, byte[] fid, Msg manifest)
    {
        try
        {
            if (!File.Exists(path)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            if (!root.TryGetProperty("fileId", out var fidProp) || fidProp.GetString() != Convert.ToHexString(fid).ToLowerInvariant()) return null;
            if (!root.TryGetProperty("size", out var sizeProp) || sizeProp.GetInt64() != manifest.Size) return null;
            if (!root.TryGetProperty("chunkSize", out var csProp) || csProp.GetInt32() != manifest.ChunkSize) return null;
            if (!root.TryGetProperty("chunks", out var chProp) || chProp.GetInt64() != manifest.Chunks) return null;
            if (!root.TryGetProperty("completed", out var doneProp)) return null;
            return doneProp.EnumerateArray().Select(e => e.GetInt64()).ToHashSet();
        }
        catch
        {
            return null;
        }
    }

    private static void SaveState(string path, byte[] fid, Msg manifest, HashSet<long> completed)
    {
        var payload = new
        {
            fileId = Convert.ToHexString(fid).ToLowerInvariant(),
            size = manifest.Size,
            chunkSize = manifest.ChunkSize,
            chunks = manifest.Chunks,
            completed = completed.OrderBy(x => x).ToArray(),
        };
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(payload));
        File.Move(tmp, path, true);
    }
}
