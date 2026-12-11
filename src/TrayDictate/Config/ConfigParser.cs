using TrayDictate.Text;

namespace TrayDictate.Config;

sealed class ConfigException(int line, string message) : Exception(line > 0 ? $"line {line}: {message}" : message)
{
    public int Line { get; } = line;
}

sealed class ParsedConfig
{
    public Dictionary<string, (string Raw, int Line)> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, Dictionary<string, (string Raw, int Line)>> Profiles { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, CommandAction> Commands { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Keyterms { get; } = [];
    public List<string> Warnings { get; } = [];
}

static class ConfigParser
{
    const string CommandsSection = "commands";
    const string KeytermsSection = "keyterms";

    public static ParsedConfig Parse(string text)
    {
        var result = new ParsedConfig();
        string? section = null;
        string? profile = null;
        var lineNo = 0;

        foreach (var rawLine in text.Split('\n'))
        {
            lineNo++;
            var line = rawLine.Trim().TrimEnd('\r');
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';')) continue;

            if (line.StartsWith('['))
            {
                if (!line.EndsWith(']')) throw new ConfigException(lineNo, $"section header is missing \"]\": {line}");
                var header = line[1..^1].Trim();
                profile = null;
                if (header.StartsWith("profile ", StringComparison.OrdinalIgnoreCase))
                {
                    profile = header[8..].Trim();
                    if (profile.Length == 0) throw new ConfigException(lineNo, "profile needs a name: [profile NAME]");
                    result.Profiles.TryAdd(profile, new(StringComparer.OrdinalIgnoreCase));
                    section = null;
                }
                else
                {
                    section = header.ToLowerInvariant();
                    var known = section is CommandsSection or KeytermsSection || Schema.Sections.Any(s => s.Name == section);
                    if (!known) result.Warnings.Add($"line {lineNo}: unknown section [{header}], ignored");
                }
                continue;
            }

            if (section == KeytermsSection)
            {
                result.Keyterms.Add(line);
                continue;
            }

            var eq = line.IndexOf('=');
            if (eq <= 0) throw new ConfigException(lineNo, $"expected \"key = value\", got \"{line}\"");
            var key = line[..eq].Trim();
            var value = line[(eq + 1)..].Trim();

            if (key.Equals("api_key", StringComparison.OrdinalIgnoreCase) || key.EndsWith(".api_key", StringComparison.OrdinalIgnoreCase))
                throw new ConfigException(lineNo, "API keys don't go in this file (it's easy to share by accident). Use the tray menu \"Set API key…\" instead, and delete this line.");

            if (profile != null)
            {
                if (!Schema.ById.TryGetValue(key, out var def))
                    throw new ConfigException(lineNo, $"unknown setting \"{key}\" in [profile {profile}] (use section.key, e.g. elevenlabs.language)");
                Validate(def, value, lineNo);
                result.Profiles[profile][def.Id] = (value, lineNo);
                continue;
            }

            switch (section)
            {
                case null:
                    throw new ConfigException(lineNo, $"\"{key}\" is outside any [section]");
                case CommandsSection:
                    try { result.Commands[Normalize(key)] = CommandAction.Parse(value); }
                    catch (FormatException e) { throw new ConfigException(lineNo, $"command \"{key}\": {e.Message}"); }
                    break;
                default:
                    if (!Schema.ById.TryGetValue($"{section}.{key}", out var setting))
                    {
                        if (Schema.Sections.Any(s => s.Name == section))
                            result.Warnings.Add($"line {lineNo}: unknown setting \"{key}\" in [{section}], ignored");
                        break;
                    }
                    Validate(setting, value, lineNo);
                    result.Values[setting.Id] = (value, lineNo);
                    break;
            }
        }
        return result;
    }

    static void Validate(SettingDef def, string value, int lineNo)
    {
        try { def.Parse(value); }
        catch (FormatException e) { throw new ConfigException(lineNo, $"{def.Key}: {e.Message}"); }
    }

    /// <summary>Command phrases are matched case-insensitively with single spaces.</summary>
    public static string Normalize(string phrase) =>
        string.Join(' ', phrase.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
