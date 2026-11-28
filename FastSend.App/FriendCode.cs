using System.Buffers.Binary;
using System.Net;
using System.Text;

namespace FastSend.App;

internal sealed record FriendInvite(
    string Id,
    string Name,
    string Avatar,
    int Port,
    List<(string Host, int Port)> Endpoints,
    byte[] Token);

internal static class FriendCode
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const string Prefix = "FSF-";

    public static string Build(FriendInvite invite)
    {
        var id = Convert.FromHexString(invite.Id.Replace("-", ""));
        if (id.Length != 16) throw new ArgumentException("ID de perfil inválido.", nameof(invite));
        if (invite.Token.Length != 16) throw new ArgumentException("Token inválido.", nameof(invite));

        var nick = Utf8Limit(invite.Name ?? "Amigo", 31);
        var avatar = Utf8Limit(invite.Avatar ?? "#6366F1", 15);
        var eps = invite.Endpoints.Take(8).ToList();
        if (eps.Count == 0) throw new InvalidOperationException("Nenhum endereço disponível para o convite.");

        var body = new byte[21 + 4 * eps.Count + 1 + nick.Length + 1 + avatar.Length + 16];
        var o = 0;
        body[o++] = 2; // versão
        body[o++] = 2; // papel: amizade
        id.CopyTo(body, o);
        o += 16;
        BinaryPrimitives.WriteUInt16BigEndian(body.AsSpan(o), (ushort)invite.Port);
        o += 2;
        body[o++] = (byte)eps.Count;

        foreach (var ep in eps)
        {
            var ip = IPAddress.Parse(ep.Host).GetAddressBytes();
            if (ip.Length != 4) throw new InvalidOperationException("Convites suportam apenas IPv4.");
            ip.CopyTo(body, o);
            o += 4;
        }

        body[o++] = (byte)nick.Length;
        nick.CopyTo(body, o);
        o += nick.Length;
        body[o++] = (byte)avatar.Length;
        avatar.CopyTo(body, o);
        o += avatar.Length;
        invite.Token.CopyTo(body, o);
        o += 16;

        var checksum = (byte)(body.Aggregate((byte)0, (a, b) => (byte)(a ^ b)) ^ 0xA5);
        var full = new byte[body.Length + 1];
        body.CopyTo(full, 0);
        full[^1] = checksum;

        return Prefix + Split(EncodeBase32(full), 4);
    }

    public static FriendInvite Parse(string input)
    {
        var str = (input ?? "").Trim().ToUpperInvariant();
        if (!str.StartsWith(Prefix, StringComparison.Ordinal))
            throw new FormatException("Código inválido. Esperado FSF-XXXX-...");

        var buf = DecodeBase32(str[Prefix.Length..]);
        if (buf.Length < 40 || buf.Length > 120) throw new FormatException("Código de amizade truncado.");

        var body = buf[..^1];
        var expected = (byte)(body.Aggregate((byte)0, (a, b) => (byte)(a ^ b)) ^ 0xA5);
        if (buf[^1] != expected) throw new FormatException("Checksum do código não confere.");

        var o = 0;
        var version = body[o++];
        var role = body[o++];
        if (version != 2 || role != 2) throw new FormatException("Este não é um convite de amizade.");
        if (body.Length - o < 19) throw new FormatException("Código incompleto.");

        var id = Convert.ToHexString(body.AsSpan(o, 16));
        o += 16;
        var port = BinaryPrimitives.ReadUInt16BigEndian(body.AsSpan(o));
        o += 2;
        var count = body[o++];

        var endpoints = new List<(string, int)>();
        for (var i = 0; i < count; i++)
        {
            if (o + 4 > body.Length) throw new FormatException("Endereços incompletos.");
            var host = $"{body[o++]}.{body[o++]}.{body[o++]}.{body[o++]}";
            endpoints.Add((host, port));
        }

        if (o >= body.Length) throw new FormatException("Nome incompleto.");
        var nickLen = body[o++];
        if (o + nickLen > body.Length) throw new FormatException("Nome inválido.");
        var name = Encoding.UTF8.GetString(body, o, nickLen);
        o += nickLen;

        if (o >= body.Length) throw new FormatException("Avatar incompleto.");
        var avatarLen = body[o++];
        if (o + avatarLen > body.Length) throw new FormatException("Avatar inválido.");
        var avatar = Encoding.UTF8.GetString(body, o, avatarLen);
        o += avatarLen;

        if (o + 16 > body.Length) throw new FormatException("Token incompleto.");
        var token = body.AsSpan(o, 16).ToArray();

        return new FriendInvite(id, name, avatar, port, endpoints, token);
    }

    private static byte[] Utf8Limit(string? text, int maxBytes)
    {
        var safe = text ?? "";
        var bytes = Encoding.UTF8.GetBytes(safe);
        if (bytes.Length <= maxBytes) return bytes;
        var chars = safe[..Math.Min(maxBytes, safe.Length)];
        while (Encoding.UTF8.GetByteCount(chars) > maxBytes && chars.Length > 0)
            chars = chars[..^1];
        return Encoding.UTF8.GetBytes(chars);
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
            var ch = raw is '-' or ' ' ? '\0' : raw;
            if (ch == '\0') continue;

            var v = Alphabet.IndexOf(ch);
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
        string.Join('-', Enumerable.Range(0, (s.Length + size - 1) / size)
            .Select(i => s.Substring(i * size, Math.Min(size, s.Length - i * size))));
}
