namespace FastSend.App;

internal static class AppLog
{
    public static void Info(string message, string? tag = null)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "fastsend-error.log");
            var prefix = string.IsNullOrWhiteSpace(tag) ? "" : $"[{tag}] ";
            File.AppendAllText(path, $"{DateTime.Now:o} | {prefix}{message}\n");
        }
        catch
        {
            // Log nunca pode derrubar a UI.
        }
    }

    public static void Error(Exception ex, string? tag = null)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "fastsend-error.log");
            var prefix = string.IsNullOrWhiteSpace(tag) ? "" : $"[{tag}] ";
            File.AppendAllText(path, $"{DateTime.Now:o} | {prefix}{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}\n---\n");
        }
        catch
        {
            // Log nunca pode derrubar a UI.
        }
    }

    public static string Tail(int lines = 12)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "fastsend-error.log");
            if (!File.Exists(path)) return "sem erros registrados";
            return File.ReadAllLines(path)
                .Where(l => l.Length > 0 && !l.StartsWith("   at ", StringComparison.Ordinal))
                .TakeLast(lines)
                .ToList() is { Count: > 0 } list
                ? string.Join(Environment.NewLine, list)
                : "sem erros registrados";
        }
        catch
        {
            return "log indisponível";
        }
    }
}
