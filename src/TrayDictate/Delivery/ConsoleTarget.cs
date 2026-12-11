using TrayDictate.App;
using TrayDictate.Config;
using TrayDictate.Platform;
using static TrayDictate.Platform.Consoles;

namespace TrayDictate.Delivery;

/// <summary>Types straight into a console's input buffer: no focus needed, so the user can keep working elsewhere.</summary>
sealed class ConsoleTarget(ConsoleSession session, Func<Settings> settings) : ITarget
{
    public ConsoleSession Session { get; } = session;
    public uint Pid { get; } = (session.Main ?? session.Processes.FirstOrDefault())?.Pid ?? session.Pids[0];
    public string Label { get; } = ConsoleLabels.For(session);
    public bool IsAlive => Consoles.IsAlive(Pid);

    public bool Deliver(IReadOnlyList<Output> outputs)
    {
        var records = Records(outputs, settings(), ProgramName);
        if (records.Count == 0) return true;
        try
        {
            Write(Pid, [.. records]);
            return true;
        }
        catch (InvalidOperationException e)
        {
            Log.Warn($"console write to \"{Label}\" failed: {e.Message}");
            return false;
        }
    }

    string ProgramName => Session.Main?.Name ?? "";

    internal static List<INPUT_RECORD> Records(IReadOnlyList<Output> outputs, Settings s, string program)
    {
        var records = new List<INPUT_RECORD>();
        foreach (var output in outputs)
        {
            switch (output)
            {
                case TextOut t:
                    foreach (var c in t.Text)
                    {
                        if (c == '\n') NewLine(records, s, program);
                        else if (c != '\r') Tap(records, c);
                    }
                    break;
                case NewLineOut:
                    NewLine(records, s, program);
                    break;
                case KeyOut k:
                    Key(records, k.Key, s);
                    break;
            }
        }
        return records;
    }

    static void Tap(List<INPUT_RECORD> r, char c, ushort vk = 0, uint state = 0)
    {
        r.Add(Consoles.Key(true, c, vk, state));
        r.Add(Consoles.Key(false, c, vk, state));
    }

    /// <summary>
    /// Phase 0 showed Claude Code reads Shift+Enter written this way as plain Enter (it would send the
    /// message), while Ctrl+J is its "insert newline". PowerShell's PSReadLine does take Shift+Enter.
    /// </summary>
    static void NewLine(List<INPUT_RECORD> r, Settings s, string program)
    {
        var style = s.NewLine;
        if (style == "auto")
            style = program.StartsWith("powershell", StringComparison.OrdinalIgnoreCase) || program.StartsWith("pwsh", StringComparison.OrdinalIgnoreCase) ? "shift_enter" : "ctrl_j";
        switch (style)
        {
            case "shift_enter": Tap(r, '\r', 0x0D, SHIFT_PRESSED); break;
            case "enter" when s.AllowEnter: Tap(r, '\r', 0x0D); break;
            default: Tap(r, '\n', 0x4A, LEFT_CTRL_PRESSED); break;
        }
    }

    static void Key(List<INPUT_RECORD> r, string key, Settings s)
    {
        switch (key)
        {
            case "Tab": Tap(r, '\t', 0x09); break;
            case "Esc": Tap(r, '\x1b', 0x1B); break;
            case "Backspace": Tap(r, '\b', 0x08); break;
            // The one place a plain Enter can be produced, and only when the user explicitly allowed it.
            case "Enter" when s.AllowEnter: Tap(r, '\r', 0x0D); break;
            case "Enter": Log.Warn("voice command asked for Enter, but output.allow_enter = no"); break;
        }
    }
}

static class ConsoleLabels
{
    /// <summary>"Huddle beacon work · claude · huddle": title, program, folder.</summary>
    public static string For(ConsoleSession s)
    {
        var parts = new List<string>();
        var title = CleanTitle(s.Title);
        if (title.Length > 0) parts.Add(title.Length > 40 ? title[..39] + "…" : title);
        if (s.Main is { } main)
        {
            parts.Add(ShortName(main.Name));
            if (main.Folder is { Length: > 0 } folder) parts.Add(Path.GetFileName(folder.TrimEnd('\\')) is { Length: > 0 } leaf ? leaf : folder);
        }
        return parts.Count > 0 ? string.Join(" · ", parts) : $"console {s.Pids[0]}";
    }

    /// <summary>Claude Code prefixes titles with a spinner glyph; drop leading symbols.</summary>
    public static string CleanTitle(string title) => new string(title.SkipWhile(c => !char.IsLetterOrDigit(c)).ToArray()).Trim();

    /// <summary>"claude.exe.old.123" → "claude".</summary>
    public static string ShortName(string processName) => processName.Split('.')[0];
}
