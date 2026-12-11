using TrayDictate.Config;

namespace TrayDictate.Text;

enum CommandKind { Text, NewLine, Paragraph, Bullet, Numbered, Wrap, Key, Off }

/// <summary>What a voice command does, parsed from config syntax like <c>wrap:"*"</c> or <c>key:Tab</c>.</summary>
sealed record CommandAction(CommandKind Kind, string Arg = "")
{
    static readonly string[] AllowedKeys = ["Tab", "Esc", "Enter", "Backspace"];

    public static CommandAction Parse(string raw)
    {
        raw = raw.Trim();
        var colon = raw.IndexOf(':');
        var name = (colon < 0 ? raw : raw[..colon]).Trim().ToLowerInvariant();
        var arg = colon < 0 ? "" : SettingDef.Unquote(raw[(colon + 1)..].Trim());

        return name switch
        {
            "newline" => new(CommandKind.NewLine),
            "paragraph" => new(CommandKind.Paragraph),
            "bullet" => new(CommandKind.Bullet),
            "numbered" => new(CommandKind.Numbered),
            "off" => new(CommandKind.Off),
            "text" when arg.Length > 0 => new(CommandKind.Text, arg),
            "wrap" when arg.Length > 0 => new(CommandKind.Wrap, arg),
            "key" => new(CommandKind.Key, AllowedKeys.FirstOrDefault(k => k.Equals(arg, StringComparison.OrdinalIgnoreCase))
                                         ?? throw new FormatException($"key must be one of {string.Join(", ", AllowedKeys)}")),
            _ => throw new FormatException($"unknown action \"{raw}\" (expected text:\"…\", newline, paragraph, bullet, numbered, wrap:\"…\", key:NAME or off)"),
        };
    }
}
