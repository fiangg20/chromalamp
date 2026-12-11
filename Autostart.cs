using Microsoft.Win32;

namespace Chromalamp;

internal static class Autostart
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Chromalamp";

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
            return key?.GetValue(ValueName) is string;
        }
        catch
        {
            return false;
        }
    }

    public static bool Set(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(KeyPath, true) ?? Registry.CurrentUser.CreateSubKey(KeyPath);
            if (enabled)
            {
                string path = Environment.ProcessPath ?? "";
                if (path.Length == 0) return false;
                key.SetValue(ValueName, "\"" + path + "\" --tray");
            }
            else
            {
                key.DeleteValue(ValueName, false);
            }
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"Could not change the startup entry: {ex.Message}");
            return false;
        }
    }
}
