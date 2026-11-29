using System.Buffers.Binary;
using System.Security.Cryptography;

namespace FastSend.App;

/// <summary>
/// Código curto da sala: 6 caracteres Crockford Base32 (sem prefixo).
/// O código é apenas um nome público; a chave AES continua no convite FS-... completo.
/// </summary>
internal static class RoomCode
{
    public const int Length = 6;
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    public static string New()
    {
        var chars = new char[Length];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }

    /// <summary>Vetor determinístico usado nos testes de paridade com o CLI.</summary>
    public static string FromBytes(byte[] bytes)
    {
        if (bytes.Length != 4) throw new ArgumentException(" espera 4 bytes.", nameof(bytes));
        var value = BinaryPrimitives.ReadUInt32BigEndian(bytes);
        var chars = new char[Length];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = Alphabet[(int)((value >> (25 - 5 * i)) & 31)];
        return new string(chars);
    }

    public static string Normalize(string? input)
    {
        var text = (input ?? "").Trim().ToUpperInvariant().Replace("-", "").Replace(" ", "");
        var map = new Dictionary<char, char>
        {
            ['I'] = '1', ['L'] = '1', ['O'] = '0', ['U'] = 'V',
        };
        return new string(text.Select(c => map.TryGetValue(c, out var mapped) ? mapped : c).ToArray());
    }

    public static bool IsValid(string? input)
    {
        var code = Normalize(input);
        return code.Length == Length && code.All(Alphabet.Contains);
    }
}
