using System.Globalization;
using TrayDictate.Input;

namespace TrayDictate.Config;

enum SettingKind { Bool, Int, Duration, String, Choice, Hotkey, Target }

/// <summary>One setting: the single source for its default, its validation and its help text.</summary>
sealed record SettingDef(string Section, string Key, string Default, SettingKind Kind, string Help, string[]? Choices = null, double Min = double.MinValue, double Max = double.MaxValue)
{
    public string Id => $"{Section}.{Key}";

    /// <summary>Parses a raw value; throws <see cref="FormatException"/> with a user-facing message.</summary>
    public object Parse(string raw)
    {
        raw = Unquote(raw.Trim());
        switch (Kind)
        {
            case SettingKind.Bool:
                return raw.ToLowerInvariant() switch
                {
                    "yes" or "true" or "on" or "1" => true,
                    "no" or "false" or "off" or "0" => false,
                    _ => throw new FormatException($"expected yes or no, got \"{raw}\""),
                };
            case SettingKind.Int:
                if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i))
                    throw new FormatException($"expected a whole number, got \"{raw}\"");
                return CheckRange(i, i.ToString(CultureInfo.InvariantCulture));
            case SettingKind.Duration:
                var d = Durations.Parse(raw);
                CheckRange(d.TotalSeconds, raw);
                return d;
            case SettingKind.Choice:
                var match = Choices!.FirstOrDefault(c => c.Equals(raw, StringComparison.OrdinalIgnoreCase))
                            ?? throw new FormatException($"expected one of: {string.Join(", ", Choices!)}; got \"{raw}\"");
                return match;
            case SettingKind.Hotkey:
                return KeyChord.Parse(raw);
            case SettingKind.Target:
                return Delivery.TargetRule.Parse(raw);
            default:
                return raw;
        }
    }

    double CheckRange(double v, string shown)
    {
        if (v < Min || v > Max) throw new FormatException($"{shown} is out of range ({Min.ToString(CultureInfo.InvariantCulture)} to {Max.ToString(CultureInfo.InvariantCulture)}{(Kind == SettingKind.Duration ? " s" : "")})");
        return v;
    }

    public static string Unquote(string s) =>
        s.Length >= 2 && s[0] == '"' && s[^1] == '"' ? s[1..^1].Replace("\\\"", "\"").Replace("\\\\", "\\") : s;
}

static class Durations
{
    public static TimeSpan Parse(string raw)
    {
        var s = raw.Trim().ToLowerInvariant();
        (string num, double scale) = s switch
        {
            _ when s.EndsWith("ms") => (s[..^2], 0.001),
            _ when s.EndsWith('s') => (s[..^1], 1.0),
            _ when s.EndsWith('m') => (s[..^1], 60.0),
            _ => (s, 1.0),
        };
        if (!double.TryParse(num.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || v < 0)
            throw new FormatException($"expected a duration like 600ms, 0.6s or 2m; got \"{raw}\"");
        return TimeSpan.FromSeconds(v * scale);
    }
}
