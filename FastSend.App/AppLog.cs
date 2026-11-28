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
}
