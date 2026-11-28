using System.Buffers.Binary;
using System.Net;
using System.Text;

namespace FastSend.App;

internal sealed record Invite(byte[] Key, int Port, List<(string Host, int Port)> Endpoints, int ChunkMb);

internal static class InviteCode
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    public static string Build(byte[] key, int port, IEnumerable<(string Host, int Port)> endpoints, int chunkMb)
    {
        if (key.Length != 16) throw new ArgumentException("A chave do convite precisa ter 16 bytes.", nameof(key));
        var eps = endpoints.Take(8).ToList();
        if (eps.Count == 0) throw new InvalidOperationException("Nenhum endereço para o convite.");

        var body = new byte[22 + 4 * eps.Count];
        var o = 0;
        body[o++] = 1;
        body[o++] = 1;
        key.CopyTo(body, o);
        o += 16;
        BinaryPrimitives.WriteUInt16BigEndian(body.AsSpan(o), (ushort)port);
        o += 2;
        body[o++] = (byte)eps.Count;

        foreach (var ep in eps)
        {
            var ip = IPAddress.Parse(ep.Host).GetAddressBytes();
            if (ip.Length != 4) throw new InvalidOperationException("Apenas IPv4 é suportado no convite.");
            ip.CopyTo(body, o);
            o += 4;
        }
        body[o] = (byte)Math.Clamp(chunkMb, 1, 255);

        var checksum = (byte)(body.Aggregate((byte)0, (a, b) => (byte)(a ^ b)) ^ 0xA5);
        var full = new byte[body.Length + 1];
        body.CopyTo(full, 0);
        full[^1] = checksum;

        var raw = EncodeBase32(full);
        return "FS-" + Split(raw, 4);
    }

    public static Invite Parse(string input)
    {
        var str = (input ?? "").Trim().ToUpperInvariant();
        if (!str.StartsWith("FS-")) throw new FormatException("Código inválido. Esperado FS-XXXX-...");

        var buf = DecodeBase32(str[3..]);
        if (buf.Length < 23 || buf.Length > 23 + 32) throw new FormatException("Código truncado.");

        var body = buf[..^1];
        var checksum = buf[^1];
        var expected = (byte)(body.Aggregate((byte)0, (a, b) => (byte)(a ^ b)) ^ 0xA5);
        if (checksum != expected) throw new FormatException("Checksum do código não confere.");

        var o = 0;
        var version = body[o++];
        var role = body[o++];
        if (version != 1 || role != 1) throw new FormatException("Versão de código não suportada.");

        var key = body.Skip(o).Take(16).ToArray();
        o += 16;
        var port = BinaryPrimitives.ReadUInt16BigEndian(body.AsSpan(o));
        o += 2;
        var count = body[o++];

        var endpoints = new List<(string, int)>();
        for (var i = 0; i < count; i++)
        {
            var host = $"{body[o++]}.{body[o++]}.{body[o++]}.{body[o++]}";
            endpoints.Add((host, port));
        }
        var chunkMb = body[o] == 0 ? 16 : body[o];

        return new Invite(key, port, endpoints, chunkMb);
    }

    private static string EncodeBase32(byte[] data)
    {
        var sb = new StringBuilder();
        var buffer = 0;
        var bits = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                sb.Append(Alphabet[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }
        if (bits > 0) sb.Append(Alphabet[(buffer << (5 - bits)) & 31]);
        return sb.ToString();
    }

    private static byte[] DecodeBase32(string str)
    {
        var result = new List<byte>();
        var buffer = 0;
        var bits = 0;

        foreach (var raw in str)
        {
            var ch = raw == '-' || raw == ' ' ? '\0' : raw;
            if (ch == '\0') continue;

            int v = Alphabet.IndexOf(ch);
            if (v < 0)
            {
                v = ch switch
                {
                    'I' or 'L' => 1,
                    'O' => 0,
                    'U' => 27,
                    _ => throw new FormatException($"Caractere inválido no código: {ch}")
                };
            }

            buffer = (buffer << 5) | v;
            bits += 5;
            if (bits >= 8)
            {
                result.Add((byte)((buffer >> (bits - 8)) & 0xff));
                bits -= 8;
            }
        }
        return result.ToArray();
    }

    private static string Split(string s, int size) =>
        string.Join('-', Enumerable.Range(0, (s.Length + size - 1) / size).Select(i => s.Substring(i * size, Math.Min(size, s.Length - i * size))));
}
