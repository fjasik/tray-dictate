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
    ApiKeyForm? _keyForm;

    public TrayApp(SingleInstance instance)
    {
        _tray = new TrayUi();
        _tray.ExitRequested += ExitThread;
        _tray.ApiKeyRequested += ShowApiKeyDialog;

        var ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        instance.OnPinged(() => ui.Post(_ => _tray.Balloon("TrayDictate is already running. Right-click this icon for options."), null));

        _config = new ConfigManager(ui);
        _hotkeys = new HotkeyHook(ui);
        var targets = new TargetResolver(_tray, () => _config.Current);
        _controller = new Controller(_tray, () => _config.Current, ui, targets);
        _controller.ApiKeyNeeded += ShowApiKeyDialog;

        _config.Problem += (message, error) => _tray.Balloon(message, error);
        _config.Changed += Apply;
        _config.Start();

        try { _hotkeys.Install(); }
        catch (InvalidOperationException e) { Log.Error("hotkeys", e); _tray.Balloon(e.Message, error: true); }
        // Windows can silently drop low-level hooks across sleep; put them back on resume.
        SystemEvents.PowerModeChanged += OnPowerModeChanged;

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
        Log.Info($"hotkeys: dictate={settings.DictateKey} ({(settings.HoldMode ? "hold" : "toggle")})");
    }

    void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode != PowerModes.Resume) return;
        Log.Info("resumed from sleep; reinstalling hooks");
        try { _hotkeys.Install(); }
        catch (InvalidOperationException ex) { Log.Error("hotkeys after resume", ex); }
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
            _config.Dispose();
            _tray.Dispose();
        }
        base.Dispose(disposing);
    }
}
