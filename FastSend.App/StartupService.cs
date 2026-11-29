using Microsoft.Win32;

namespace FastSend.App;

internal static class StartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "FastSend";

    public static void Sync(bool enabled, bool startMinimized)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
                ?? Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            if (key is null) return;

            if (!enabled)
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
                return;
            }

            var exe = Application.ExecutablePath;
            if (string.IsNullOrWhiteSpace(exe)) return;
            var cmd = '"' + exe + '"';
            if (startMinimized) cmd += " --minimized";
            key.SetValue(ValueName, cmd);
        }
        catch (Exception ex)
        {
            AppLog.Error(ex, "startup-sync");
            throw;
        }
    }

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
            var value = key?.GetValue(ValueName) as string;
            return !string.IsNullOrWhiteSpace(value);
        }
        catch
        {
            return false;
        }
    }
}
