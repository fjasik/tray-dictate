using System.Windows.Forms;
using TrayDictate.Config;
using TrayDictate.Platform;
using TrayDictate.Ui;

namespace TrayDictate.App;

/// <summary>Application root: owns the tray, the config and (from Phase 2) the dictation controller.</summary>
sealed class TrayApp : ApplicationContext
{
    readonly TrayUi _tray;
    readonly ConfigManager _config;
    ApiKeyForm? _keyForm;

    public TrayApp(SingleInstance instance)
    {
        _tray = new TrayUi();
        _tray.ExitRequested += ExitThread;
        _tray.ApiKeyRequested += ShowApiKeyDialog;

        var ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        instance.OnPinged(() => ui.Post(_ => _tray.Balloon("TrayDictate is already running. Right-click this icon for options."), null));

        _config = new ConfigManager(ui);
        _config.Problem += (message, error) => _tray.Balloon(message, error);
        _config.Changed += Apply;
        _config.Start();

        if (_config.Current.PinTrayIcon) _ = TrayPromotion.PromoteAsync();
        if (CredentialStore.Lookup().Key == null) ui.Post(_ => ShowApiKeyDialog(), null);
    }

    void Apply(Settings settings)
    {
        Log.IncludeTranscripts = settings.LogTranscripts;
        try { Autostart.Apply(settings.StartWithWindows); }
        catch (Exception e) { Log.Error("autostart update failed", e); }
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
            _config.Dispose();
            _tray.Dispose();
        }
        base.Dispose(disposing);
    }
}
