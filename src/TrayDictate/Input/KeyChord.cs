using System.Windows.Forms;

namespace TrayDictate.Input;

[Flags]
enum Mods { None = 0, Ctrl = 1, Shift = 2, Alt = 4, Win = 8 }

/// <summary>A hotkey: modifiers plus one keyboard key or mouse side button.</summary>
sealed record KeyChord(Mods Modifiers, Keys Key, int MouseButton)
{
    public bool IsMouse => MouseButton != 0;

    public static KeyChord Parse(string raw)
    {
        var parts = raw.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) throw new FormatException("hotkey is empty");
        var mods = Mods.None;
        foreach (var m in parts[..^1])
        {
            mods |= m.ToLowerInvariant() switch
            {
                "ctrl" or "control" => Mods.Ctrl,
                "shift" => Mods.Shift,
                "alt" => Mods.Alt,
                "win" => Mods.Win,
                _ => throw new FormatException($"unknown modifier \"{m}\" (Ctrl, Shift, Alt, Win)"),
            };
        }

        var name = parts[^1];
        if (name.Equals("Mouse4", StringComparison.OrdinalIgnoreCase)) return new(mods, Keys.None, 4);
        if (name.Equals("Mouse5", StringComparison.OrdinalIgnoreCase)) return new(mods, Keys.None, 5);
        if (name.Length == 1 && char.IsDigit(name[0])) name = "D" + name;
        if (!Enum.TryParse<Keys>(name, ignoreCase: true, out var key) || key == Keys.None || (key & Keys.Modifiers) != 0
            || key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LControlKey or Keys.RControlKey or Keys.LShiftKey or Keys.RShiftKey or Keys.LMenu or Keys.RMenu)
            throw new FormatException($"unknown key \"{parts[^1]}\"");
        return new(mods, key, 0);
    }

    public override string ToString()
    {
        var parts = new List<string>();
        foreach (var m in new[] { Mods.Ctrl, Mods.Shift, Mods.Alt, Mods.Win })
            if (Modifiers.HasFlag(m)) parts.Add(m.ToString());
        parts.Add(IsMouse ? $"Mouse{MouseButton}" : Key.ToString());
        return string.Join('+', parts);
    }
}
