using TrayDictate.Delivery;
using TrayDictate.Input;
using TrayDictate.Text;

namespace TrayDictate.Config;

/// <summary>Effective settings: defaults, then the file's sections, then the active profile.</summary>
sealed class Settings
{
    readonly Dictionary<string, object> _values;

    Settings(Dictionary<string, object> values, IReadOnlyDictionary<string, CommandAction> commands, IReadOnlyList<string> keyterms, IReadOnlyList<string> warnings)
    {
        _values = values;
        Commands = commands;
        Keyterms = keyterms;
        Warnings = warnings;
    }

    public static Settings Defaults { get; } = Build(new ParsedConfig());

    public static Settings Build(ParsedConfig parsed)
    {
        var raw = Schema.All.ToDictionary(d => d.Id, d => d.Default, StringComparer.OrdinalIgnoreCase);
        foreach (var (id, v) in parsed.Values) raw[id] = v.Raw;

        var profile = raw["general.active_profile"];
        if (!profile.Equals("default", StringComparison.OrdinalIgnoreCase))
        {
            if (!parsed.Profiles.TryGetValue(profile, out var overrides))
            {
                var line = parsed.Values.TryGetValue("general.active_profile", out var p) ? p.Line : 0;
                throw new ConfigException(line, $"active_profile = {profile}, but there is no [profile {profile}] section");
            }
            foreach (var (id, v) in overrides) raw[id] = v.Raw;
        }

        var values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in Schema.All) values[def.Id] = def.Parse(raw[def.Id]);

        var commands = new Dictionary<string, CommandAction>(StringComparer.OrdinalIgnoreCase);
        foreach (var (phrase, action) in Schema.DefaultCommands) commands[ConfigParser.Normalize(phrase)] = CommandAction.Parse(action);
        foreach (var (phrase, action) in parsed.Commands) commands[phrase] = action;
        foreach (var off in commands.Where(c => c.Value.Kind == CommandKind.Off).Select(c => c.Key).ToList()) commands.Remove(off);

        var keyterms = parsed.Keyterms.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return new Settings(values, commands, keyterms, parsed.Warnings.ToList());
    }

    T Get<T>(string id) => (T)_values[id];
    public object this[string id] => _values[id];

    public IReadOnlyDictionary<string, CommandAction> Commands { get; }
    public IReadOnlyList<string> Keyterms { get; }
    public IReadOnlyList<string> Warnings { get; }

    public string ActiveProfile => Get<string>("general.active_profile");
    public bool StartWithWindows => Get<bool>("general.start_with_windows");
    public bool PinTrayIcon => Get<bool>("general.pin_tray_icon");
    public bool Sounds => Get<bool>("general.sounds");
    public bool LogTranscripts => Get<bool>("general.log_transcripts");

    public string Model => Get<string>("elevenlabs.model");
    public string Language => Get<string>("elevenlabs.language");
    public string SecondaryLanguage => Get<string>("elevenlabs.secondary_language");
    public TimeSpan PhrasePause => Get<TimeSpan>("elevenlabs.phrase_pause");
    public TimeSpan MaxPhrase => Get<TimeSpan>("elevenlabs.max_phrase");

    public KeyChord DictateKey => Get<KeyChord>("hotkeys.dictate");
    public KeyChord PinKey => Get<KeyChord>("hotkeys.pin_target");
    public KeyChord UnpinKey => Get<KeyChord>("hotkeys.unpin_target");
    public bool HoldMode => Get<string>("hotkeys.mode") == "hold";

    public string Microphone => Get<string>("recording.microphone");
    public TimeSpan MaxDuration => Get<TimeSpan>("recording.max_duration");
    public TimeSpan AutoStopAfterSilence => Get<TimeSpan>("recording.auto_stop_after_silence");

    public TargetRule Target => Get<TargetRule>("output.target");
    public string NewLine => Get<string>("output.newline");
    public bool AllowEnter => Get<bool>("output.allow_enter");
    public bool RestoreClipboard => Get<bool>("output.restore_clipboard");

    public string Fillers => Get<string>("text.fillers");
    public bool SmartCase => Get<bool>("text.smart_case");

    public bool VoiceCommands => Get<bool>("voice_commands.enabled");
    public TimeSpan PauseBefore => Get<TimeSpan>("voice_commands.pause_before");
    public TimeSpan PauseAfter => Get<TimeSpan>("voice_commands.pause_after");
    public string EscapeWord => Get<string>("voice_commands.escape_word");
}
