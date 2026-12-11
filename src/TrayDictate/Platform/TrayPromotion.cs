using Microsoft.Win32;
using TrayDictate.App;

namespace TrayDictate.Platform;

/// <summary>
/// Windows 11 keeps a per-app "show in taskbar" flag under NotifyIconSettings. Explorer creates our entry
/// a moment after the icon first appears, so we poll briefly and then set IsPromoted on our own entry only.
/// </summary>
static class TrayPromotion
{
    const string Root = @"Control Panel\NotifyIconSettings";

    public static async Task PromoteAsync()
    {
        var exe = Environment.ProcessPath;
        if (exe == null) return;
        for (var attempt = 0; attempt < 40; attempt++)
        {
            if (TrySet(exe)) { Log.Info("tray icon promoted to the taskbar"); return; }
            await Task.Delay(250);
        }
        Log.Warn("tray icon entry not found; pin it via Settings > Personalization > Taskbar");
    }

    static bool TrySet(string exe)
    {
        using var root = Registry.CurrentUser.OpenSubKey(Root);
        if (root == null) return false;
        foreach (var name in root.GetSubKeyNames())
        {
            using var key = Registry.CurrentUser.OpenSubKey($@"{Root}\{name}", writable: true);
            if (key?.GetValue("ExecutablePath") is string path && string.Equals(path, exe, StringComparison.OrdinalIgnoreCase))
            {
                if (key.GetValue("IsPromoted") is not 1) key.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                return true;
            }
        }
        return false;
    }
}
