namespace FastSend.App;

internal static class Program
{
    // Mantém o entry point síncrono: async Task Main ignora [STAThread] e quebra
    // Clipboard/diálogos modais do WinForms.
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Any(a => string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase)))
        {
            Environment.ExitCode = SelfTest.RunAsync().GetAwaiter().GetResult() ? 0 : 1;
            return;
        }

        if (args.Any(a => string.Equals(a, "--friend-selftest", StringComparison.OrdinalIgnoreCase)))
        {
            FriendSelfTest.RunAsync().GetAwaiter().GetResult();
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
