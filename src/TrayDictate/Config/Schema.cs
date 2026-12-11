namespace TrayDictate.Config;

/// <summary>Every setting TrayDictate knows, in the order they appear in the generated config file.</summary>
static class Schema
{
    public static readonly (string Name, string? Help)[] Sections =
    [
        ("general", null),
        ("elevenlabs", "The API key is NOT set here: use the tray menu \"Set API key…\" (stored in\nWindows Credential Manager), or the ELEVENLABS_API_KEY environment variable."),
        ("hotkeys", null),
        ("recording", null),
        ("output", null),
        ("text", null),
        ("voice_commands", "Spoken phrases that produce formatting instead of words (the phrases live in [commands]).\nOnly counted when said with a short pause before and after, like Dragon.\nSay the escape word first to type the words instead, e.g. \"literal new line\"."),
    ];

    public static readonly SettingDef[] All =
    [
        new("general", "active_profile", "default", SettingKind.String, "Which [profile NAME] section to apply on top of these settings."),
        new("general", "start_with_windows", "no", SettingKind.Bool, "Start TrayDictate when you log in to Windows."),
        new("general", "pin_tray_icon", "yes", SettingKind.Bool, "Keep the tray icon always visible instead of in the hidden \"^\" overflow."),
        new("general", "sounds", "yes", SettingKind.Bool, "Play a short chime when dictation starts and stops."),
        new("general", "log_transcripts", "no", SettingKind.Bool, "Write transcript text to the log file (for debugging). Off = only events."),

        new("elevenlabs", "model", "scribe_v2_realtime", SettingKind.Choice, "Speech-to-text model.", ["scribe_v2_realtime", "scribe_v3_live"]),
        new("elevenlabs", "language", "en", SettingKind.String, "Main language as a code (en, pl, de, …) or auto to detect it."),
        new("elevenlabs", "secondary_language", "", SettingKind.String, "Another language you sometimes mix in, e.g. pl. Empty = none."),
        new("elevenlabs", "phrase_pause", "0.6s", SettingKind.Duration, "How long a pause ends a phrase, i.e. when text gets typed. 0.2s – 3s.", Min: 0.2, Max: 3),
        new("elevenlabs", "max_phrase", "10s", SettingKind.Duration, "Type what you have after this long even without a pause (keeps background noise\nfrom holding text back). 3s – 30s.", Min: 3, Max: 30),

        new("hotkeys", "dictate", "F7", SettingKind.Hotkey, "Key names: F1–F24, Pause, ScrollLock, Insert, Mouse4, Mouse5, letters/digits,\nwith modifiers like Ctrl+Alt+D. The keys are swallowed: the app in front never sees them."),
        new("hotkeys", "pin_target", "Ctrl+F7", SettingKind.Hotkey, "Pin the pane or window you are in right now as the target."),
        new("hotkeys", "unpin_target", "Ctrl+Shift+F7", SettingKind.Hotkey, "Forget the pinned target."),
        new("hotkeys", "mode", "toggle", SettingKind.Choice, "toggle = press to start, press to stop.  hold = talk while the key is held.", ["toggle", "hold"]),

        new("recording", "microphone", "", SettingKind.String, "Microphone name (or part of it). Empty = the Windows default input device."),
        new("recording", "max_duration", "5m", SettingKind.Duration, "Hard limit for one dictation, whatever is heard (a TV never counts as silence,\nso this is the safety net against a forgotten hotkey). 0 = unlimited.", Min: 0, Max: 86400),
        new("recording", "auto_stop_after_silence", "60s", SettingKind.Duration, "Stop automatically after this long without speech (avoids paying for silence).\n0 = never.", Min: 0, Max: 3600),

        new("output", "target", "active", SettingKind.Target, "Where text goes when nothing is pinned. Rules can be combined with \"&\":\n  active          = the window/pane in front when you press the dictate key\n  process:NAME    = a console running NAME           e.g. process:claude\n  title:PATTERN   = console title matches (* ?)      e.g. title:*huddle*\n  folder:PATH     = console's working folder         e.g. folder:C:\\code\\huddle\nSeveral matches -> the one used most recently. No match -> active."),
        new("output", "newline", "auto", SettingKind.Choice, "How a line break is typed into terminals.\n  auto        = Ctrl+J for Claude Code, Shift+Enter for PowerShell\n  ctrl_j      = Ctrl+J\n  shift_enter = Shift+Enter (NOT safe in Claude Code: it sends the message)\n  enter       = plain Enter (needs allow_enter = yes)", ["auto", "ctrl_j", "shift_enter", "enter"]),
        new("output", "allow_enter", "no", SettingKind.Bool, "Allow the tool to press a plain Enter at all. With \"no\" it can never send a message."),
        new("output", "restore_clipboard", "yes", SettingKind.Bool, "Put your clipboard back after a clipboard-paste delivery."),

        new("text", "fillers", "remove", SettingKind.Choice, "What to do with filler sounds (um, uh, erm, mm):\n  remove | keep | dash (\" — \") | ellipsis (\"…\")", ["remove", "keep", "dash", "ellipsis"]),
        new("text", "smart_case", "yes", SettingKind.Bool, "Lowercase a phrase's first word when it continues the previous sentence."),

        new("voice_commands", "enabled", "yes", SettingKind.Bool, "Turn voice commands on or off."),
        new("voice_commands", "pause_before", "200ms", SettingKind.Duration, "Minimum pause before a command phrase.", Min: 0, Max: 3),
        new("voice_commands", "pause_after", "100ms", SettingKind.Duration, "Minimum pause after it (punctuation or the end of a phrase also counts).", Min: 0, Max: 3),
        new("voice_commands", "escape_word", "literal", SettingKind.String, "Say this before a command phrase to type the words instead."),
    ];

    /// <summary>Default [commands]: spoken phrase → action. Users override or switch them off with "off".</summary>
    public static readonly (string Phrase, string Action)[] DefaultCommands =
    [
        ("new line", "newline"),
        ("new paragraph", "paragraph"),
        ("next item", "bullet"),
        ("next element", "bullet"),
        ("bullet point", "bullet"),
        ("numbered item", "numbered"),
        ("open quote", "text:\"\\\"\""),
        ("close quote", "text:\"\\\"\""),
        ("open paren", "text:\"(\""),
        ("close paren", "text:\")\""),
        ("open bracket", "text:\"[\""),
        ("close bracket", "text:\"]\""),
        ("italics on", "wrap:\"*\""),
        ("italics off", "wrap:\"*\""),
        ("bold on", "wrap:\"**\""),
        ("bold off", "wrap:\"**\""),
        ("code on", "wrap:\"`\""),
        ("code off", "wrap:\"`\""),
        ("code block", "text:\"```\""),
    ];

    public static readonly Dictionary<string, SettingDef> ById = All.ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);
}
