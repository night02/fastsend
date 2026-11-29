using System.Security.Cryptography;

namespace FastSend.App;

/// <summary>
/// Protege segredos locais com DPAPI do Windows, vinculados ao usuário atual.
/// Mantém leitura de valores antigos em hexadecimal para migração suave.
/// </summary>
internal static class SecretVault
{
    private const string Prefix = "dpapi:";

    public static string Protect(byte[] value)
    {
        try
        {
            var protectedBytes = ProtectedData.Protect(value, null, DataProtectionScope.CurrentUser);
            return Prefix + Convert.ToBase64String(protectedBytes);
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "dpapi-protect");
            return Convert.ToHexString(value);
        }
    }

    public static byte[] Unprotect(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return Array.Empty<byte>();

        try
        {
            if (value.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            {
                var payload = Convert.FromBase64String(value[Prefix.Length..]);
                return ProtectedData.Unprotect(payload, null, DataProtectionScope.CurrentUser);
            }

            // Formato antigo: hex simples. Será reescrito protegido no próximo save.
            return Convert.FromHexString(value);
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "dpapi-unprotect");
            return Array.Empty<byte>();
        }
    }
}
