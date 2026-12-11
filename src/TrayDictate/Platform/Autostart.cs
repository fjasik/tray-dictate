using Microsoft.Win32;

namespace TrayDictate.Platform;

static class Autostart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "TrayDictate";

    public static void Apply(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        var command = $"\"{Environment.ProcessPath}\"";
        if (enabled)
        {
            if (key.GetValue(Name) as string != command) key.SetValue(Name, command);
        }
        else if (key.GetValue(Name) != null)
        {
            key.DeleteValue(Name, throwOnMissingValue: false);
        }
    }
}
