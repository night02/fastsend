using System.Security.Cryptography;

namespace FastSend.App;

internal static class SelfTest
{
    public static async Task RunAsync()
    {
        var log = Path.Combine(AppContext.BaseDirectory, "selftest.txt");
        var lines = new List<string>();
        var temp = Path.Combine(Path.GetTempPath(), "fastsend-selftest-" + Guid.NewGuid().ToString("N"));
        var src = Path.Combine(temp, "origem");
        var dst = Path.Combine(temp, "destino");

        try
        {
            Directory.CreateDirectory(Path.Combine(src, "sub"));
            await File.WriteAllBytesAsync(Path.Combine(src, "a.bin"), RandomNumberGenerator.GetBytes(3 * 1024 * 1024));
            await File.WriteAllBytesAsync(Path.Combine(src, "sub", "b.bin"), RandomNumberGenerator.GetBytes(2 * 1024 * 1024 + 123));
            await File.WriteAllBytesAsync(Path.Combine(src, "vazio.txt"), Array.Empty<byte>());

            var port = 22000 + Random.Shared.Next(400);
            var rootKey = RandomNumberGenerator.GetBytes(16);
            var code = InviteCode.Build(rootKey, port, new[] { ("127.0.0.1", port) }, 1);
            lines.Add("codigo=" + code);

            var parsed = InviteCode.Parse(code);
            if (!parsed.Key.SequenceEqual(rootKey)) throw new Exception("chave do código divergente");
            if (parsed.Port != port) throw new Exception("porta do código divergente");

            using var sender = await Sender.StartAsync(src, port, rootKey, 1, _ => { });
            await Receiver.RunAsync(parsed, dst, 3, true, _ => { });

            var sourceFiles = Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(src, f).Replace('\\', '/'))
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToList();
            var destFiles = Directory.EnumerateFiles(dst, "*", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(dst, f).Replace('\\', '/'))
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToList();

            if (!sourceFiles.SequenceEqual(destFiles)) throw new Exception("lista de arquivos divergente");
            foreach (var rel in sourceFiles)
            {
                var a = await File.ReadAllBytesAsync(Path.Combine(src, rel.Replace('/', Path.DirectorySeparatorChar)));
                var b = await File.ReadAllBytesAsync(Path.Combine(dst, rel.Replace('/', Path.DirectorySeparatorChar)));
                if (!a.SequenceEqual(b)) throw new Exception("conteúdo divergente: " + rel);
            }

            lines.Add("OK: pasta enviada, recebida e verificada byte a byte.");
        }
        catch (Exception ex)
        {
            lines.Add("FALHOU: " + ex.Message);
        }
        finally
        {
            File.WriteAllLines(log, lines);
            try { Directory.Delete(temp, true); } catch { }
        }
    }
}
