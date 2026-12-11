using System.Text.Json;
using TrayDictate.App;
using TrayDictate.Config;
using TrayDictate.Platform;
using TrayDictate.Ui;

namespace TrayDictate.Delivery;

/// <summary>
/// Decides where text goes when dictation starts: the pin, else the config's target rule, else the window in front.
/// A pin is saved as a rule (program + folder) so it survives restarts and picks up the next session in that folder.
/// </summary>
sealed class TargetResolver(TrayUi tray, Banner banner, Func<Settings> settings)
{
    sealed record SavedPin(string Process, string? Folder, string Label);

    SavedPin? _pin = LoadPin();
    uint _pinnedPid;
    IntPtr _pinnedWindow;
    readonly Dictionary<string, DateTime> _lastUsed = [];

    public bool HasPin => _pin != null || _pinnedWindow != IntPtr.Zero;
    public string? PinnedKey { get; private set; }

    public string Describe()
    {
        if (_pin != null) return $"{_pin.Label} (pinned)";
        if (_pinnedWindow != IntPtr.Zero) return $"{Native.WindowTitle(_pinnedWindow)} (pinned)";
        var rule = settings().Target;
        return rule.IsActive ? "window in front" : rule.ToString();
    }

    public ITarget Resolve(Settings s)
    {
        var target = ResolveCore(s);
        if (target is ConsoleTarget c) _lastUsed[c.Session.Key] = DateTime.UtcNow;
        return target;
    }

    ITarget ResolveCore(Settings s)
    {
        if (_pinnedWindow != IntPtr.Zero)
        {
            if (Native.IsWindow(_pinnedWindow)) return ForWindow(_pinnedWindow);
            _pinnedWindow = IntPtr.Zero;
            banner.ShowMessage("The pinned window is gone; typing into the window in front", TimeSpan.FromSeconds(3));
        }

        if (_pin != null)
        {
            if (_pinnedPid != 0 && Consoles.IsAlive(_pinnedPid) && Consoles.Inspect(_pinnedPid, withText: false) is { } live)
                return new ConsoleTarget(live, settings);
            var rule = new TargetRule(_pin.Process, null, _pin.Folder);
            if (Best(rule) is { } match)
            {
                _pinnedPid = match.Main?.Pid ?? match.Pids[0];
                PinnedKey = match.Key;
                return new ConsoleTarget(match, settings);
            }
            banner.ShowMessage($"Pinned \"{_pin.Label}\" isn't running; typing into the window in front", TimeSpan.FromSeconds(3));
            return Active();
        }

        if (!s.Target.IsActive)
        {
            if (Best(s.Target) is { } match) return new ConsoleTarget(match, settings);
            banner.ShowMessage($"No console matches \"{s.Target}\"; typing into the window in front", TimeSpan.FromSeconds(3));
        }
        return Active();
    }

    /// <summary>Among matching consoles, the one dictated into most recently, else the newest.</summary>
    ConsoleSession? Best(TargetRule rule) =>
        Consoles.All()
            .Where(c => rule.Matches(c.Processes.Select(p => p.Name), c.Title, c.Main?.Folder))
            .OrderByDescending(c => _lastUsed.GetValueOrDefault(c.Key))
            .ThenByDescending(c => c.Main?.Started ?? DateTime.MinValue)
            .FirstOrDefault();

    ITarget Active()
    {
        // Unattended test runs must never type into whatever the person at the PC is using.
        if (Environment.GetEnvironmentVariable("TRAYDICTATE_TEST_AUDIO") != null) return new DiscardTarget();
        var hwnd = Native.GetForegroundWindow();
        if (IsTerminalWindow(hwnd) && PaneLocator.Locate(hwnd) is { } pane) return new ConsoleTarget(pane, settings);
        return ForWindow(hwnd);
    }

    ClipboardTarget ForWindow(IntPtr hwnd)
    {
        var title = Native.WindowTitle(hwnd);
        var target = new ClipboardTarget(hwnd, title.Length > 0 ? title : "window in front", () => settings().RestoreClipboard, IsTerminalWindow(hwnd));
        target.LeftOnClipboard += _ => tray.Balloon("Couldn't switch to the target window, so the text is on your clipboard. Paste it with Ctrl+V.");
        return target;
    }

    public static bool IsTerminalWindow(IntPtr hwnd) =>
        Native.ClassName(hwnd) is "CASCADIA_HOSTING_WINDOW_CLASS" or "ConsoleWindowClass" or "PseudoConsoleWindow";

    // ---- pinning ----

    /// <summary>Pins the pane or window that has focus right now.</summary>
    public void PinFocused()
    {
        var hwnd = Native.GetForegroundWindow();
        if (IsTerminalWindow(hwnd))
        {
            if (PaneLocator.Locate(hwnd) is { } pane) { Pin(pane); return; }
            banner.ShowMessage("Couldn't tell which pane that is. Pick it from the tray menu: Choose target", TimeSpan.FromSeconds(4));
            return;
        }
        if (hwnd == IntPtr.Zero || Native.ProcessIdOf(hwnd) == Environment.ProcessId) return;
        _pin = null;
        _pinnedPid = 0;
        PinnedKey = null;
        _pinnedWindow = hwnd;
        SavePin(null);
        Pinned($"{Native.WindowTitle(hwnd)} (window; pastes, so it needs focus)");
    }

    public void Pin(ConsoleSession session)
    {
        var main = session.Main;
        if (main == null) return;
        _pinnedWindow = IntPtr.Zero;
        _pinnedPid = main.Pid;
        PinnedKey = session.Key;
        _pin = new SavedPin(ConsoleLabels.ShortName(main.Name), main.Folder, ConsoleLabels.For(session));
        SavePin(_pin);
        Pinned(_pin.Label);
    }

    public void Unpin()
    {
        _pin = null;
        _pinnedPid = 0;
        _pinnedWindow = IntPtr.Zero;
        PinnedKey = null;
        SavePin(null);
        tray.SetTargetLabel(Describe());
        banner.ShowMessage($"Unpinned. Target: {Describe()}", TimeSpan.FromSeconds(2));
    }

    void Pinned(string label)
    {
        Log.Info($"pinned: {label}");
        tray.SetTargetLabel(Describe());
        banner.ShowMessage($"Pinned: {label}", TimeSpan.FromSeconds(2.5));
    }

    /// <summary>Consoles worth offering in the menu: ones in a visible terminal window.</summary>
    public static List<ConsoleSession> MenuSessions() =>
        Consoles.All().Where(c => c.HostWindow != IntPtr.Zero || IsVisible(c.ConsoleWindow)).OrderBy(c => ConsoleLabels.For(c)).ToList();

    static bool IsVisible(IntPtr hwnd) => hwnd != IntPtr.Zero && IsWindowVisible(hwnd);
    [System.Runtime.InteropServices.DllImport("user32")] static extern bool IsWindowVisible(IntPtr hwnd);

    static SavedPin? LoadPin()
    {
        try
        {
            if (!File.Exists(AppPaths.State)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(AppPaths.State));
            return doc.RootElement.TryGetProperty("pin", out var pin) && pin.ValueKind == JsonValueKind.Object
                ? pin.Deserialize<SavedPin>()
                : null;
        }
        catch (Exception e) when (e is IOException or JsonException) { Log.Warn($"state.json unreadable: {e.Message}"); return null; }
    }

    static void SavePin(SavedPin? pin)
    {
        try { File.WriteAllText(AppPaths.State, JsonSerializer.Serialize(new { pin }, new JsonSerializerOptions { WriteIndented = true })); }
        catch (IOException e) { Log.Warn($"couldn't save state.json: {e.Message}"); }
    }

    /// <summary>Last resort when a target can't take the text: the clipboard, so nothing is lost.</summary>
    public void Fallback(ITarget failed, IReadOnlyList<Output> outputs)
    {
        var text = Outputs.ToPlainText(outputs, Environment.NewLine);
        try { System.Windows.Forms.Clipboard.SetText(text); }
        catch (System.Runtime.InteropServices.ExternalException) { Log.Warn("fallback: clipboard locked"); return; }
        Log.Warn($"delivery to \"{failed.Label}\" failed; text put on the clipboard");
        tray.Balloon($"Couldn't type into \"{failed.Label}\". The text is on your clipboard.");
    }
}

/// <summary>Test-mode stand-in for "the window in front": logs and drops the text.</summary>
sealed class DiscardTarget : ITarget
{
    public string Label => "(test mode: discarded)";
    public bool IsAlive => true;
    public bool Deliver(IReadOnlyList<Output> outputs)
    {
        Log.Info($"test mode, discarded: {Outputs.ToPlainText(outputs, "\n")}");
        return true;
    }
}
