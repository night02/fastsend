using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace FastSend.App;

internal sealed class CtrlMsg
{
    [JsonPropertyName("op")] public string? Op { get; set; }
    [JsonPropertyName("ok")] public bool? Ok { get; set; }
    [JsonPropertyName("error")] public string? Error { get; set; }
    [JsonPropertyName("id")] public string? Id { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("avatar")] public string? Avatar { get; set; }
    [JsonPropertyName("endpoints")] public string? Endpoints { get; set; }
    [JsonPropertyName("secret")] public string? Secret { get; set; }
    [JsonPropertyName("source")] public string? Source { get; set; }
    [JsonPropertyName("invite")] public string? Invite { get; set; }
    [JsonPropertyName("code")] public string? Code { get; set; }
    [JsonPropertyName("lastSeen")] public DateTime? LastSeen { get; set; }
}

internal sealed record ConnectDecision(bool Accepted, string Destination, string Error);

internal static class CtrlProto
{
    public const int ControlPort = 7781;
    public static readonly byte[] Magic = Encoding.ASCII.GetBytes("FCTRL");
    private const int HelloLength = 8 + 16 + 8;

    public static string KeyId(byte[] root) =>
        Convert.ToHexString(SHA256.HashData(root))[..16].ToLowerInvariant();

    public static async Task<byte[]> WriteHelloAsync(Stream stream, byte[] root)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hello = new byte[HelloLength];
        Magic.CopyTo(hello, 0);
        salt.CopyTo(hello, 8);
        Convert.FromHexString(KeyId(root)).CopyTo(hello, 24);
        await stream.WriteAsync(hello);
        return Proto.DeriveKey(root, salt);
    }

    public static async Task<byte[]> ReadHelloAsync(SocketReader reader, Func<string, byte[]?> resolveRoot)
    {
        var hello = await reader.ReadExactlyAsync(HelloLength);
        if (!hello.AsSpan(0, Magic.Length).SequenceEqual(Magic))
            throw new InvalidDataException("Conexão não é do FastSend.");

        var keyId = Convert.ToHexString(hello.AsSpan(24, 8)).ToLowerInvariant();
        var root = resolveRoot(keyId)
            ?? throw new InvalidDataException("Esta conexão não é de um contato conhecido.");
        return Proto.DeriveKey(root, hello.AsSpan(8, 16).ToArray());
    }

    public static string SerializeEndpoints(IEnumerable<(string Host, int Port)> endpoints) =>
        string.Join(",", endpoints.Select(e => $"{e.Host}:{e.Port}"));

    public static List<(string Host, int Port)> ParseEndpoints(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return new List<(string, int)>();
        return value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ParseEndpoint)
            .Where(e => e.Host.Length > 0 && e.Port > 0)
            .Take(8)
            .ToList();
    }

    public static (string Host, int Port) ParseEndpoint(string value)
    {
        var text = (value ?? "").Trim();
        var at = text.LastIndexOf(':');
        if (at <= 0 || at == text.Length - 1) return ("", 0);
        var host = text[..at];
        return int.TryParse(text[(at + 1)..], out var port) && port is > 0 and <= 65535
            ? (host, port)
            : ("", 0);
    }

    public static List<(string Host, int Port)> WithRemote(
        IEnumerable<(string Host, int Port)> endpoints,
        string? remoteIp,
        int port)
    {
        var list = endpoints.Distinct().Take(8).ToList();
        if (!string.IsNullOrWhiteSpace(remoteIp))
        {
            list.RemoveAll(e => e.Host == remoteIp && e.Port == port);
            list.Insert(0, (remoteIp, port));
        }
        return list.Take(8).ToList();
    }
}
