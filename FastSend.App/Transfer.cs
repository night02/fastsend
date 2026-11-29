using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;

namespace FastSend.App;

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

    public static async Task<TcpClient> ConnectAnyAsync(IEnumerable<(string Host, int Port)> endpoints)
    {
        Exception? last = null;
        foreach (var ep in endpoints)
        {
            var client = new TcpClient();
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2.5));
                await client.ConnectAsync(ep.Host, ep.Port, cts.Token);
                client.SendBufferSize = 4 * 1024 * 1024;
                client.ReceiveBufferSize = 4 * 1024 * 1024;
                return client;
            }
            catch (Exception ex)
            {
                last = ex;
                client.Dispose();
            }
        }
        throw last ?? new IOException("Nenhum endereço do convite respondeu.");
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
    private readonly TcpListener _listener;
    private readonly byte[] _root;
    private readonly byte[] _fid;
    private readonly Archive _archive;
    private readonly int _chunkSize;
    private readonly long _chunks;
    private readonly Action<TransferStatus> _update;
    private readonly RateLimiter _limiter;
    private readonly TransferGate? _gate;
    private readonly DateTime _started = DateTime.UtcNow;
    private readonly SemaphoreSlim _manifestLock = new(1, 1);
    private Msg? _manifest;
    private int _connections;
    private readonly FileProgressTracker _progress;
    private bool _running = true;

    private Sender(
        Archive archive,
        int port,
        byte[] root,
        int chunkMb,
        Action<TransferStatus> update,
        long bytesPerSecond,
        TransferGate? gate)
    {
        _root = root;
        _fid = Proto.FileId(root);
        _archive = archive;
        _chunkSize = Math.Max(1, chunkMb) * 1024 * 1024;
        _chunks = Math.Max(1, (_archive.TotalSize + _chunkSize - 1) / _chunkSize);
        _update = update;
        _limiter = new RateLimiter(bytesPerSecond);
        _gate = gate;
        _progress = new FileProgressTracker(_archive.Files, _chunkSize, _archive.TotalSize);
        _listener = new TcpListener(IPAddress.Any, port);
    }

    public static Task<Sender> StartAsync(
        string source,
        int port,
        byte[] root,
        int chunkMb,
        Action<TransferStatus> update,
        long bytesPerSecond = 0,
        TransferGate? gate = null) =>
        StartAsync(Archive.FromSource(source), port, root, chunkMb, update, bytesPerSecond, gate);

    /// <summary>Hospeda um conjunto de arquivos/pastas já montado no Archive.</summary>
    public static async Task<Sender> StartAsync(
        Archive archive,
        int port,
        byte[] root,
        int chunkMb,
        Action<TransferStatus> update,
        long bytesPerSecond = 0,
        TransferGate? gate = null)
    {
        var sender = new Sender(archive, port, root, chunkMb, update, bytesPerSecond, gate);
        sender._listener.Start();
        sender.Publish("esperando receptor");
        _ = Task.Run(sender.AcceptLoopAsync);
        await Task.CompletedTask;
        return sender;
    }

    private async Task AcceptLoopAsync()
    {
        var token = _gate?.Token ?? CancellationToken.None;
        while (_running)
        {
            TcpClient client;
            try
            {
                token.ThrowIfCancellationRequested();
                client = await _listener.AcceptTcpClientAsync().WaitAsync(token);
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
            _ = Task.Run(() => HandleAsync(client));
        }
    }

    private async Task HandleAsync(TcpClient client)
    {
        client.NoDelay = true;
        client.SendBufferSize = 4 * 1024 * 1024;
        client.ReceiveBufferSize = 4 * 1024 * 1024;
        await using var stream = client.GetStream();
        var reader = new SocketReader(stream);
        using var archiveReader = _archive.OpenReader();
        var connected = false;
        var token = _gate?.Token ?? CancellationToken.None;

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
                    var manifest = await GetManifestAsync().WaitAsync(token);
                    await Proto.SendJsonAsync(stream, key, manifest).WaitAsync(token);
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
                    var offset = i * _chunkSize;
                    var length = (int)Math.Min(_chunkSize, _archive.TotalSize - offset);
                    var buffer = new byte[Math.Max(0, length)];
                    var read = await archiveReader.ReadAtAsync(offset, buffer, buffer.Length);
                    await _limiter.WaitAsync(read);
                    await Proto.WriteFrameAsync(
                        stream,
                        key,
                        Proto.MakeChunk(i, buffer, read),
                        Proto.ChunkAad(_fid, i)).WaitAsync(token);

                    _progress.Mark(i, read);
                    Publish("enviando");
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
            client.Dispose();
        }
    }

    private async Task<Msg> GetManifestAsync()
    {
        if (_manifest != null) return _manifest;
        await _manifestLock.WaitAsync();
        try
        {
            if (_manifest == null)
            {
                var sha = await _archive.ComputeSha256Async();
                _manifest = _archive.ToManifest(_archive.DisplayName, _chunkSize, _chunks, sha);
            }
            return _manifest;
        }
        finally
        {
            _manifestLock.Release();
        }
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
        };
        _progress.ApplyTo(status, _archive.DisplayName);
        _update(status);
    }

    public void Dispose()
    {
        _running = false;
        try { _listener.Stop(); } catch { }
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
        TransferGate? gate = null)
    {
        var started = DateTime.UtcNow;
        var token = gate?.Token ?? CancellationToken.None;
        token.ThrowIfCancellationRequested();
        var manifest = await FetchManifestAsync(invite).WaitAsync(token);
        if (manifest.Ok == false) throw new IOException(manifest.Error ?? "Falha no manifesto.");

        var chunkSize = manifest.ChunkSize > 0 ? manifest.ChunkSize : 16 * 1024 * 1024;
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
                TcpClient? client = null;
                var connected = false;
                try
                {
                    client = await NetHelpers.ConnectAnyAsync(invite.Endpoints).WaitAsync(token);
                    client.NoDelay = true;
                    var stream = client.GetStream();
                    var reader = new SocketReader(stream);
                    var key = await Proto.HandshakeClientAsync(stream, invite.Key).WaitAsync(token);
                    connected = true;
                    Interlocked.Increment(ref connections);
                    Publish("baixando");

                    using var writer = archive.OpenWriter();
                    var savedCount = 0;

                    while (scheduler.Remaining > 0)
                    {
                        var i = scheduler.Take();
                        if (i < 0) break;
                        if (gate is not null) await gate.WaitAsync();

                        await Proto.SendJsonAsync(stream, key, new Msg { Op = "chunk", I = i }).WaitAsync(token);
                        var pt = await Proto.ReadFrameAsync(reader, key, Proto.ChunkAad(fid, i)).WaitAsync(token);
                        var (index, data) = Proto.ParseChunk(pt);
                        if (index != i) throw new InvalidDataException("Servidor respondeu outro chunk.");

                        await writer.WriteAtAsync(i * chunkSize, data, data.Length).WaitAsync(token);
                        scheduler.Done(i);
                        progress.Mark(i, data.Length);

                        Interlocked.Add(ref downloaded, data.Length);
                        Publish("baixando");

                        savedCount++;
                        if (savedCount % 50 == 0 || scheduler.Remaining == 0)
                        {
                            lock (stateLock) Save();
                        }
                    }

                    Interlocked.Decrement(ref connections);
                    client.Dispose();
                    return;
                }
                catch
                {
                    client?.Dispose();
                    if (connected) Interlocked.Decrement(ref connections);
                    if (token.IsCancellationRequested) throw new OperationCanceledException(token);
                    scheduler.FailInflight();
                    failures++;
                    Publish($"reconectando ({failures})");
                    if (failures > 200) throw;
                    await Task.Delay(Math.Min(3000, 250 * failures)).WaitAsync(token);
                }
            }
        }

        try
        {
            var pool = Enumerable.Range(0, Math.Max(1, workers)).Select(_ => WorkerAsync());
            await Task.WhenAll(pool);

            Publish("verificando integridade");
            var hash = await archive.ComputeSha256Async();
            if (!string.Equals(hash, manifest.Sha256, StringComparison.OrdinalIgnoreCase))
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
            };
            progress.ApplyTo(status, status.FileName);
            update(status);
            throw;
        }
    }

    private static async Task<Msg> FetchManifestAsync(Invite invite)
    {
        using var client = await NetHelpers.ConnectAnyAsync(invite.Endpoints);
        client.NoDelay = true;
        var stream = client.GetStream();
        var reader = new SocketReader(stream);
        var key = await Proto.HandshakeClientAsync(stream, invite.Key);
        await Proto.SendJsonAsync(stream, key, new Msg { Op = "manifest" });
        return await Proto.RecvJsonAsync<Msg>(reader, key);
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
