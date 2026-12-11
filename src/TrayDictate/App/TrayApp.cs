using Microsoft.Win32;
using System.Windows.Forms;
using TrayDictate.Config;
using TrayDictate.Delivery;
using TrayDictate.Input;
using TrayDictate.Platform;
using TrayDictate.Ui;

namespace TrayDictate.App;

/// <summary>Application root: owns the tray, the config, the hotkeys and the dictation controller.</summary>
sealed class TrayApp : ApplicationContext
{
    readonly TrayUi _tray;
    readonly ConfigManager _config;
    readonly HotkeyHook _hotkeys;
    readonly Controller _controller;
    readonly TargetResolver _targets;
    readonly Banner _banner = new();
    ApiKeyForm? _keyForm;
    DateTime _pickingSince;
    bool _picking;

    public TrayApp(SingleInstance instance)
    {
        _tray = new TrayUi();
        _tray.ExitRequested += ExitThread;
        _tray.ApiKeyRequested += ShowApiKeyDialog;

        var ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        instance.OnPinged(() => ui.Post(_ => _tray.Balloon("TrayDictate is already running. Right-click this icon for options."), null));

        _config = new ConfigManager(ui);
        _hotkeys = new HotkeyHook(ui);
        _targets = new TargetResolver(_tray, _banner, () => _config.Current);
        _controller = new Controller(_tray, () => _config.Current, ui, _targets);
        _tray.TargetMenuOpening += BuildTargetMenu;
        _tray.MenuOpening += RefreshAccountLines;
        _hotkeys.LeftClick += OnLeftClick;
        _controller.ApiKeyNeeded += ShowApiKeyDialog;

        _config.Problem += (message, error) => _tray.Balloon(message, error);
        _config.Changed += Apply;
        _config.Start();

        try { _hotkeys.Install(); }
        catch (InvalidOperationException e) { Log.Error("hotkeys", e); _tray.Balloon(e.Message, error: true); }
        // Windows can silently drop low-level hooks across sleep; put them back on resume.
        SystemEvents.PowerModeChanged += OnPowerModeChanged;

        _tray.SetTargetLabel(_targets.Describe());
        if (_config.Current.PinTrayIcon) _ = TrayPromotion.PromoteAsync();
        if (CredentialStore.Lookup().Key == null) ui.Post(_ => ShowApiKeyDialog(), null);
    }

    void Apply(Settings settings)
    {
        Log.IncludeTranscripts = settings.LogTranscripts;
        try { Autostart.Apply(settings.StartWithWindows); }
        catch (Exception e) { Log.Error("autostart update failed", e); }

        _hotkeys.Clear();
        _hotkeys.Bind(settings.DictateKey, _controller.DictateKeyDown, _controller.DictateKeyUp);
        _hotkeys.Bind(settings.PinKey, _targets.PinFocused);
        _hotkeys.Bind(settings.UnpinKey, _targets.Unpin);
        _tray.SetTargetLabel(_targets.Describe());
        Log.Info($"hotkeys: dictate={settings.DictateKey} ({(settings.HoldMode ? "hold" : "toggle")})");
    }

    void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend)
        {
            Log.Info("suspending; stopping any dictation");
            _ = _controller.StopIfRunningAsync();
            return;
        }
        if (e.Mode != PowerModes.Resume) return;
        Log.Info("resumed from sleep; reinstalling hooks");
        try { _hotkeys.Install(); }
        catch (InvalidOperationException ex) { Log.Error("hotkeys after resume", ex); }
    }

    string? _accountLine;
    DateTime _accountCheckedAt;

    void RefreshAccountLines()
    {
        var (key, _) = CredentialStore.Lookup();
        _tray.SetInfoLines(key == null ? "No API key set" : _accountLine, Usage.Summary());
        // Plan and credits change slowly; one lookup a minute at most, and the menu updates when it lands.
        if (key == null || DateTime.Now - _accountCheckedAt < TimeSpan.FromMinutes(1)) return;
        _accountCheckedAt = DateTime.Now;
        _ = UpdateAccountAsync(key);
    }

    async Task UpdateAccountAsync(string key)
    {
        _accountLine = await Stt.ElevenLabsAccount.DescribeAsync(key);
        _tray.SetInfoLines(_accountLine, Usage.Summary());
    }

    void BuildTargetMenu(ToolStripMenuItem menu)
    {
        menu.DropDownItems.Clear();
        var keys = _config.Current;
        menu.DropDownItems.Add(new ToolStripMenuItem("Follow active window", null, (_, _) => _targets.Unpin()) { Checked = !_targets.HasPin });
        menu.DropDownItems.Add(new ToolStripMenuItem("Pin a pane or window…", null, (_, _) => StartPicking()) { ShortcutKeyDisplayString = keys.PinKey.ToString() });
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(new ToolStripMenuItem("Terminal sessions") { Enabled = false });
        var sessions = TargetResolver.MenuSessions();
        if (sessions.Count == 0) menu.DropDownItems.Add(new ToolStripMenuItem("(none open)") { Enabled = false });
        foreach (var session in sessions)
        {
            var s = session;
            menu.DropDownItems.Add(new ToolStripMenuItem(ConsoleLabels.For(s), null, (_, _) => _targets.Pin(s)) { Checked = s.Key == _targets.PinnedKey });
        }
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(new ToolStripMenuItem("Unpin", null, (_, _) => _targets.Unpin()) { Enabled = _targets.HasPin, ShortcutKeyDisplayString = keys.UnpinKey.ToString() });
    }

    void StartPicking()
    {
        _picking = true;
        _pickingSince = DateTime.UtcNow;
        _banner.ShowMessage("Click the pane or window TrayDictate should type into  ·  Esc to cancel", TimeSpan.FromSeconds(20));
        _hotkeys.KeyFilter = key =>
        {
            if (key != Keys.Escape || !_picking) return false;
            _picking = false;
            _hotkeys.KeyFilter = null;
            _banner.ShowMessage("Cancelled", TimeSpan.FromSeconds(1));
            return true;
        };
        var timeout = new System.Windows.Forms.Timer { Interval = 20000 };
        timeout.Tick += (_, _) => { timeout.Dispose(); _picking = false; _hotkeys.KeyFilter = null; };
        timeout.Start();
    }

    void OnLeftClick()
    {
        // The click that chose the menu item arrives here too; only clicks after it count.
        if (!_picking || DateTime.UtcNow - _pickingSince < TimeSpan.FromMilliseconds(400)) return;
        _picking = false;
        _hotkeys.KeyFilter = null;
        // Let the clicked window take focus (and Windows Terminal move focus to the clicked pane) first.
        var wait = new System.Windows.Forms.Timer { Interval = 300 };
        wait.Tick += (_, _) => { wait.Dispose(); _targets.PinFocused(); };
        wait.Start();
    }

    void ShowApiKeyDialog()
    {
        if (_keyForm is { IsDisposed: false }) { _keyForm.Activate(); return; }
        _keyForm = new ApiKeyForm();
        _keyForm.FormClosed += (_, _) => _keyForm = null;
        _keyForm.Show();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            _hotkeys.Dispose();
            _banner.Dispose();
            _config.Dispose();
            _tray.Dispose();
        }
        base.Dispose(disposing);
    }
}
