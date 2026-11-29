using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace FastSend.App;

internal static class FriendSelfTest
{
    public static async Task RunAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "fastsend-friend-test-" + Guid.NewGuid().ToString("N"));
        var dirA = Path.Combine(root, "A");
        var dirB = Path.Combine(root, "B");
        var destA = Path.Combine(root, "recebido");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(dirB);
        Directory.CreateDirectory(destA);

        FriendService? serviceA = null;
        FriendService? serviceB = null;

        try
        {
            var storeA = new ProfileStore(dirA);
            var storeB = new ProfileStore(dirB);
            var roomsA = new RoomStore(dirA);
            var portA = FreePort();
            var portB = FreePort();
            var filePort = FreePort();
            storeA.UpdateProfile("Alice", "#6366F1");
            storeB.UpdateProfile("Bob", "#22D3EE");

            var inviteReceived = new TaskCompletionSource<(string Code, string Destination, string From)>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            serviceA = FriendService.Start(
                storeA,
                portA,
                _ => Task.FromResult(true),
                (_, _) => Task.FromResult(new ConnectDecision(true, destA, "")),
                (code, destination, from) => inviteReceived.TrySetResult((code, destination, from.Nickname)),
                code => roomsA.Find(code));

            serviceB = FriendService.Start(
                storeB,
                portB,
                _ => Task.FromResult(true),
                (_, _) => Task.FromResult(new ConnectDecision(true, dirB, "")),
                (_, _, _) => { });

            if (!serviceA.Listening || !serviceB.Listening)
                throw new InvalidOperationException($"Não foi possível abrir as portas de controle {portA}/{portB}.");

            var token = RandomNumberGenerator.GetBytes(16);
            storeA.AddInviteToken(token);
            var friendCode = FriendCode.Build(new FriendInvite(
                storeA.Profile.Id,
                storeA.Profile.Nickname,
                storeA.Profile.AvatarColor,
                portA,
                NetHelpers.LocalEndpoints(portA),
                token));

            var parsed = FriendCode.Parse(friendCode);
            if (!parsed.Token.SequenceEqual(token))
                throw new InvalidOperationException("Token do convite não conferiu.");
            if (!string.Equals(parsed.Id, storeA.Profile.Id, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("ID do convite não conferiu.");
            if (!string.Equals(parsed.Name, "Alice", StringComparison.Ordinal))
                throw new InvalidOperationException("Nome do convite não conferiu.");

            var peer = await serviceB.SendFriendRequestAsync(parsed);
            if (!string.Equals(peer.Nickname, "Alice", StringComparison.Ordinal))
                throw new InvalidOperationException("Perfil recebido não confere.");
            if (storeA.Contacts.Count != 1 || storeB.Contacts.Count != 1)
                throw new InvalidOperationException("Amizade não foi salva nos dois lados.");

            var contact = storeB.Contacts[0];

            var shortRoom = RoomCode.New();
            roomsA.Add(shortRoom, "FS-RESOLVIDO-PELO-AMIGO");
            var resolved = await serviceB.RequestRoomAsync(contact, shortRoom);
            if (!string.Equals(resolved, "FS-RESOLVIDO-PELO-AMIGO", StringComparison.Ordinal))
                throw new InvalidOperationException("Sala curta não foi resolvida pelo canal de amigo.");

            await serviceB.SendConnectRequestAsync(contact, "arquivo-teste.txt");

            var fileKey = RandomNumberGenerator.GetBytes(16);
            var fileCode = InviteCode.Build(fileKey, filePort, NetHelpers.LocalEndpoints(filePort), 16);
            await serviceB.SendInviteAsync(contact, fileCode);

            var received = await inviteReceived.Task.WaitAsync(TimeSpan.FromSeconds(15));
            if (!string.Equals(received.Code, fileCode, StringComparison.Ordinal))
                throw new InvalidOperationException("Convite de arquivo não chegou intacto.");
            if (!string.Equals(received.Destination, destA, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Destino autorizado não confere.");
            if (!string.Equals(received.From, "Bob", StringComparison.Ordinal))
                throw new InvalidOperationException("Remetente não confere.");

            var message = "OK: amizade, autorização e convite de arquivo funcionaram.";
            Console.WriteLine(message);
            var resultPath = Path.Combine(AppContext.BaseDirectory, "friend-selftest.txt");
            File.WriteAllText(resultPath, $"{message}\nconvite={friendCode}\narquivo={fileCode}\n");
        }
        finally
        {
            serviceA?.Dispose();
            serviceB?.Dispose();
            try { Directory.Delete(root, true); } catch { }
        }
    }

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
