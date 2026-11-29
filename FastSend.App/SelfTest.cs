using System.Security.Cryptography;
using System.Text.Json;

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

            var room = RoomCode.New();
            if (room.Length != 6 || !RoomCode.IsValid(room))
                throw new Exception("código de sala deve ter 6 caracteres válidos");
            if (!RoomCode.IsValid(RoomCode.Normalize("ab12cd")))
                throw new Exception("normalização do código de sala falhou");
            if (RoomCode.FromBytes(Convert.FromHexString("ABCDEF01")) != "NWVVR1")
                throw new Exception("vetor de paridade do código de sala divergente");
            var roomStore = new RoomStore(Path.Combine(temp, "salas"));
            roomStore.Add(room, code);
            if (!string.Equals(roomStore.Find(room), code, StringComparison.Ordinal))
                throw new Exception("sala curta não resolveu para o convite completo");
            if (!roomStore.ExpiresAt(room).HasValue)
                throw new Exception("sala não informou validade");
            lines.Add($"sala={room}");

            var roomsDir = Path.Combine(temp, "salas");
            File.WriteAllText(Path.Combine(roomsDir, "rooms.json"), JsonSerializer.Serialize(new
            {
                Rooms = new[]
                {
                    new { Code = room, Invite = code, CreatedAt = DateTime.UtcNow - TimeSpan.FromMinutes(31) },
                },
            }));
            if (new RoomStore(roomsDir).Find(room) is not null)
                throw new Exception("sala expirada ainda resolveu");
            var revoke = new RoomStore(roomsDir);
            revoke.Add(room, code);
            revoke.Remove(room);
            if (revoke.Find(room) is not null)
                throw new Exception("revogação da sala falhou");
            lines.Add("OK: sala expira em 30 minutos e pode ser revogada.");

            var gate = new TransferGate();
            gate.Cancel();
            if (!gate.Canceled) throw new Exception("cancelamento cooperativo não foi registrado");
            gate.Reset();
            if (gate.Canceled) throw new Exception("barreira não foi reiniciada após cancelamento");
            lines.Add("OK: cancelamento cooperativo e reinício da barreira.");

            TransferStatus? lastSend = null;
            TransferStatus? lastRecv = null;
            using var sender = await Sender.StartAsync(src, port, rootKey, 1, s => lastSend = s);
            await Receiver.RunAsync(parsed, dst, 3, true, s => lastRecv = s);

            if (lastSend is null || lastSend.CurrentFileCount != 3)
                throw new Exception("progresso por arquivo no envio não foi calculado");
            if (lastRecv is null || lastRecv.CurrentFileCount != 3 ||
                lastRecv.CurrentFileTotal <= 0 || lastRecv.CurrentFileDone != lastRecv.CurrentFileTotal)
                throw new Exception("progresso por arquivo no recebimento divergente");
            lines.Add("OK: progresso por arquivo calculado no envio e no recebimento.");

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

            var looseA = Path.Combine(temp, "solto-a.bin");
            var looseB = Path.Combine(temp, "solto-b.bin");
            await File.WriteAllBytesAsync(looseA, RandomNumberGenerator.GetBytes(1234));
            await File.WriteAllBytesAsync(looseB, RandomNumberGenerator.GetBytes(4321));
            var loose = Archive.FromPaths(new[] { looseA, looseB });
            if (loose.Files.Count != 2 || loose.Files[0].Offset != 0 ||
                loose.Files[1].Offset != loose.Files[0].Size || loose.TotalSize != 5555 ||
                !loose.DisplayName.Contains("2 arquivos", StringComparison.Ordinal))
                throw new Exception("origem múltipla não montou offsets/nome corretamente");
            lines.Add("OK: vários arquivos soltos em um único convite.");

            // Migração de segredos antigos em texto puro para DPAPI.
            var profileDir = Path.Combine(temp, "perfil");
            Directory.CreateDirectory(profileDir);
            var legacySecret = RandomNumberGenerator.GetBytes(16);
            var legacyToken = RandomNumberGenerator.GetBytes(16);
            var contactsPath = Path.Combine(profileDir, "contacts.json");
            var invitesPath = Path.Combine(profileDir, "invites.json");
            File.WriteAllText(contactsPath, JsonSerializer.Serialize(new
            {
                Contacts = new[]
                {
                    new
                    {
                        Id = "TESTE", Name = "Legado", Avatar = "#6366F1",
                        Endpoints = new[] { "127.0.0.1:7781" },
                        Secret = Convert.ToHexString(legacySecret),
                        AddedAt = DateTime.UtcNow,
                    },
                },
            }));
            File.WriteAllText(invitesPath, JsonSerializer.Serialize(new
            {
                Tokens = new[]
                {
                    new { Token = Convert.ToHexString(legacyToken), CreatedAt = DateTime.UtcNow },
                },
            }));
            var store = new ProfileStore(profileDir);
            if (store.Contacts.Count != 1 || !store.Contacts[0].Secret.SequenceEqual(legacySecret))
                throw new Exception("migração do contato falhou");
            if (store.InviteTokens.Count != 1 || !store.InviteTokens[0].SequenceEqual(legacyToken))
                throw new Exception("migração do convite falhou");
            if (!File.ReadAllText(contactsPath).Contains("dpapi:", StringComparison.Ordinal) ||
                !File.ReadAllText(invitesPath).Contains("dpapi:", StringComparison.Ordinal))
                throw new Exception("segredos não foram protegidos com DPAPI");
            lines.Add("OK: segredos antigos migrados para DPAPI.");

            var routed = RemoteAccess.BuildEndpoints(7777, "100.64.9.9", new[]
            {
                ("192.168.1.10", 7777), ("100.64.0.2", 7777),
            });
            if (routed[0].Host != "100.64.0.2" || routed[1].Host != "100.64.9.9")
                throw new Exception("ordenação dos endpoints remotos divergente");
            lines.Add("OK: endpoints Tailscale/DDNS priorizados no convite.");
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
