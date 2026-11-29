using System.Buffers.Binary;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FastSend.App;

internal static class Proto
{
    public static readonly byte[] Magic = Encoding.ASCII.GetBytes("FASTSEND");
    public const byte TypeJson = 1;
    public const byte TypeChunk = 2;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static byte[] DeriveKey(byte[] root, byte[] salt) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, root, 16, salt, Encoding.ASCII.GetBytes("fastsend-v1"));

    public static byte[] FileId(byte[] root) => SHA256.HashData(root)[..16];

    public static byte[] ChunkAad(byte[] fileId, long index)
    {
        var b = new byte[24];
        fileId.CopyTo(b, 0);
        BinaryPrimitives.WriteUInt64BigEndian(b.AsSpan(16), (ulong)index);
        return b;
    }

    public static async Task<byte[]> HandshakeClientAsync(Stream stream, byte[] root)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hello = new byte[24];
        Magic.CopyTo(hello, 0);
        salt.CopyTo(hello, 8);
        await stream.WriteAsync(hello);
        return DeriveKey(root, salt);
    }

    public static async Task<byte[]> HandshakeServerAsync(SocketReader reader, byte[] root)
    {
        var magic = await reader.ReadExactlyAsync(8);
        if (!magic.SequenceEqual(Magic)) throw new InvalidDataException("Conexão não é FastSend.");
        var salt = await reader.ReadExactlyAsync(16);
        return DeriveKey(root, salt);
    }

    public static async Task WriteFrameAsync(Stream stream, byte[] key, byte[] plaintext, byte[]? aad = null)
    {
        var iv = RandomNumberGenerator.GetBytes(12);
        var ct = new byte[plaintext.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(iv, plaintext, ct, tag, aad ?? Array.Empty<byte>());

        var head = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(head, 12 + 16 + ct.Length);
        await stream.WriteAsync(head);
        await stream.WriteAsync(iv);
        await stream.WriteAsync(tag);
        await stream.WriteAsync(ct);
    }

    public static async Task<byte[]> ReadFrameAsync(SocketReader reader, byte[] key, byte[]? aad = null)
    {
        var head = await reader.ReadExactlyAsync(4);
        var len = BinaryPrimitives.ReadInt32BigEndian(head);
        if (len < 28 || len > 512 * 1024 * 1024) throw new InvalidDataException("Frame inválido.");

        var body = await reader.ReadExactlyAsync(len);
        var iv = body.AsSpan(0, 12);
        var tag = body.AsSpan(12, 16);
        var ct = body.AsSpan(28);
        var pt = new byte[ct.Length];

        using var aes = new AesGcm(key, 16);
        aes.Decrypt(iv, ct, tag, pt, aad ?? Array.Empty<byte>());
        return pt;
    }

    public static async Task SendJsonAsync<T>(Stream stream, byte[] key, T msg)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(msg, JsonOptions);
        var pt = new byte[json.Length + 1];
        pt[0] = TypeJson;
        json.CopyTo(pt, 1);
        await WriteFrameAsync(stream, key, pt);
    }

    public static async Task<T> RecvJsonAsync<T>(SocketReader reader, byte[] key)
    {
        var pt = await ReadFrameAsync(reader, key);
        if (pt.Length == 0 || pt[0] != TypeJson) throw new InvalidDataException("Esperava JSON.");
        return JsonSerializer.Deserialize<T>(pt.AsSpan(1), JsonOptions)
            ?? throw new InvalidDataException("JSON vazio.");
    }

    public static byte[] MakeChunk(long index, byte[] data, int count)
    {
        var pt = new byte[9 + count];
        pt[0] = TypeChunk;
        BinaryPrimitives.WriteUInt64BigEndian(pt.AsSpan(1), (ulong)index);
        data.AsSpan(0, count).CopyTo(pt.AsSpan(9));
        return pt;
    }

    public static (long Index, byte[] Data) ParseChunk(byte[] pt)
    {
        if (pt.Length < 9 || pt[0] != TypeChunk) throw new InvalidDataException("Esperava chunk.");
        var index = (long)BinaryPrimitives.ReadUInt64BigEndian(pt.AsSpan(1));
        return (index, pt[9..]);
    }
}

internal sealed class SocketReader
{
    private readonly Stream _stream;
    private byte[] _buffer = new byte[256 * 1024];
    private int _start;
    private int _end;

    public SocketReader(Stream stream) => _stream = stream;

    public async Task<byte[]> ReadExactlyAsync(int count)
    {
        var result = new byte[count];
        var written = 0;
        while (written < count)
        {
            if (_start < _end)
            {
                var take = Math.Min(count - written, _end - _start);
                Buffer.BlockCopy(_buffer, _start, result, written, take);
                _start += take;
                written += take;
                continue;
            }

            var n = await _stream.ReadAsync(_buffer, 0, _buffer.Length);
            if (n == 0) throw new EndOfStreamException("Conexão fechada.");
            _start = 0;
            _end = n;
        }
        return result;
    }
}

internal sealed class Msg
{
    [JsonPropertyName("op")] public string? Op { get; set; }
    [JsonPropertyName("pv")] public int Pv { get; set; }
    [JsonPropertyName("preferredChunk")] public int PreferredChunk { get; set; }
    [JsonPropertyName("ok")] public bool? Ok { get; set; }
    [JsonPropertyName("error")] public string? Error { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("size")] public long Size { get; set; }
    [JsonPropertyName("chunkSize")] public int ChunkSize { get; set; }
    [JsonPropertyName("chunks")] public long Chunks { get; set; }
    [JsonPropertyName("sha256")] public string? Sha256 { get; set; }
    [JsonPropertyName("i")] public long I { get; set; }
    [JsonPropertyName("files")] public List<FileMsg>? Files { get; set; }
}

internal sealed class FileMsg
{
    [JsonPropertyName("p")] public string? P { get; set; }
    [JsonPropertyName("s")] public long S { get; set; }
    [JsonPropertyName("o")] public long O { get; set; }
}

internal sealed class TransferStatus
{
    public string Mode { get; set; } = "send";
    public string FileName { get; set; } = "—";
    public string Text { get; set; } = "iniciando";
    public long Total { get; set; }
    public long Done { get; set; }
    public int Connections { get; set; }
    public long ChunksDone { get; set; }
    public long ChunksTotal { get; set; }
    public string CurrentFileName { get; set; } = "—";
    public long CurrentFileDone { get; set; }
    public long CurrentFileTotal { get; set; }
    public int CurrentFileIndex { get; set; } = -1;
    public int CurrentFileCount { get; set; }
    public string? Code { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public string? Error { get; set; }
    public string Transport { get; set; } = "—";
    public double RttMs { get; set; } = -1;
}
