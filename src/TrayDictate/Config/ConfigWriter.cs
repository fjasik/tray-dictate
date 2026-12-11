using System.Text;

namespace TrayDictate.Config;

/// <summary>Generates the commented-out default config (sshd_config style) from <see cref="Schema"/>.</summary>
static class ConfigWriter
{
    public const string RepoUrl = "https://github.com/fjasik/tray-dictate";

    public static string DefaultFile()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# TrayDictate configuration");
        sb.AppendLine("# Every setting is shown at its default value, commented out.");
        sb.AppendLine("# Uncomment a line and change it to override. Save: it applies immediately.");
        sb.AppendLine($"# Full reference: {RepoUrl}#configuration");

        foreach (var (name, help) in Schema.Sections)
        {
            sb.AppendLine().AppendLine($"[{name}]");
            if (help != null) AppendComment(sb, help).AppendLine();
            var first = true;
            foreach (var def in Schema.All.Where(d => d.Section == name))
            {
                if (!first) sb.AppendLine();
                first = false;
                AppendComment(sb, def.Help);
                sb.AppendLine($"# {def.Key} = {def.Default}");
            }
        }

        sb.AppendLine().AppendLine("[commands]");
        AppendComment(sb, "phrase = action.  Actions: text:\"...\", newline, paragraph, bullet, numbered,\n                           wrap:\"*\" (on/off pairs), key:Tab, key:Esc, off (disables a default)");
        var width = Schema.DefaultCommands.Max(c => c.Phrase.Length);
        foreach (var (phrase, action) in Schema.DefaultCommands)
            sb.AppendLine($"# {phrase.PadRight(width)} = {action}");

        sb.AppendLine();
        AppendComment(sb, "Profiles override any setting as section.key; pick one with active_profile.");
        sb.AppendLine("# [profile polish]");
        sb.AppendLine("# elevenlabs.language = pl");
        sb.AppendLine("# text.fillers = ellipsis");

        sb.AppendLine().AppendLine("[keyterms]");
        AppendComment(sb, "Words to recognise better (names, jargon). One per line, no quotes.\nThis section must stay last: every line below it is part of the word list.");
        sb.AppendLine("# ElevenLabs");
        sb.AppendLine("# Claude");
        return sb.ToString();
    }

    static StringBuilder AppendComment(StringBuilder sb, string text)
    {
        foreach (var line in text.Split('\n')) sb.AppendLine(line.Length == 0 ? "#" : $"# {line}");
        return sb;
    }
}
