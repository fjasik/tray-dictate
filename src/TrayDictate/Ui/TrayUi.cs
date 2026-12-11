using System.Diagnostics;
using System.Windows.Forms;
using TrayDictate.App;
using TrayDictate.Config;

namespace TrayDictate.Ui;

/// <summary>The tray icon and its small menu. Everything else lives in the config file.</summary>
sealed class TrayUi : IDisposable
{
    readonly NotifyIcon _icon;
    readonly ToolStripMenuItem _account = new() { Enabled = false, Visible = false };
    readonly ToolStripMenuItem _usage = new() { Enabled = false, Visible = false };
    readonly ToolStripSeparator _accountSeparator = new() { Visible = false };
    readonly ToolStripMenuItem _status = new("TrayDictate: Idle") { Enabled = false };
    readonly ToolStripMenuItem _target = new("Target: window in front") { Enabled = false };
    readonly ToolStripMenuItem _chooseTarget = new("Choose target");
    TrayState _state = TrayState.Idle;
    string _tooltipDetail = "";

    public event Action? ExitRequested;
    public event Action? ApiKeyRequested;
    /// <summary>Raised just before the target submenu opens, so its items can be rebuilt fresh.</summary>
    public event Action<ToolStripMenuItem>? TargetMenuOpening;
    /// <summary>Raised as the menu opens, so the account and usage lines are current.</summary>
    public event Action? MenuOpening;

    public TrayUi()
    {
        var menu = new ContextMenuStrip();
        _chooseTarget.DropDownItems.Add(new ToolStripMenuItem("…") { Enabled = false });
        _chooseTarget.DropDownOpening += (_, _) => TargetMenuOpening?.Invoke(_chooseTarget);

        menu.Opening += (_, _) => MenuOpening?.Invoke();
        menu.Items.AddRange(
        [
            _account,
            _usage,
            _accountSeparator,
            _status,
            _target,
            new ToolStripSeparator(),
            _chooseTarget,
            new ToolStripMenuItem("Set API key…", null, (_, _) => ApiKeyRequested?.Invoke()),
            new ToolStripMenuItem("Configure…", null, (_, _) => OpenConfig()),
            new ToolStripMenuItem("Help / About", null, (_, _) => OpenUrl(ConfigWriter.RepoUrl)),
            new ToolStripMenuItem("Exit", null, (_, _) => ExitRequested?.Invoke()),
        ]);

        _icon = new NotifyIcon { Icon = TrayIcons.For(TrayState.Idle), ContextMenuStrip = menu, Visible = true };
        UpdateTooltip();
    }

    public void SetState(TrayState state, string? detail = null)
    {
        _state = state;
        _icon.Icon = TrayIcons.For(state);
        _status.Text = "TrayDictate: " + state switch
        {
            TrayState.Recording => "Recording",
            TrayState.Finishing => "Finishing",
            TrayState.Error => "Error",
            _ => "Idle",
        };
        _tooltipDetail = detail ?? "";
        UpdateTooltip();
    }

    /// <summary>Top-of-menu info lines; null hides a line, and the separator goes when both are hidden.</summary>
    public void SetInfoLines(string? account, string? usage)
    {
        Show(_account, account);
        Show(_usage, usage);
        _accountSeparator.Visible = account != null || usage != null;
    }

    static void Show(ToolStripMenuItem item, string? text)
    {
        item.Visible = text != null;
        if (text != null) item.Text = text;
    }

    public void SetTargetLabel(string label)
    {
        _target.Text = "Target: " + label;
        UpdateTooltip();
    }

    /// <summary>Shows the last bit of what's being heard; the tooltip is limited to 127 characters.</summary>
    public void SetLiveText(string text)
    {
        _tooltipDetail = text.Length > 60 ? "…" + text[^59..] : text;
        UpdateTooltip();
    }

    void UpdateTooltip()
    {
        var text = $"{_status.Text}\n{_target.Text}";
        if (_tooltipDetail.Length > 0) text += "\n" + _tooltipDetail;
        _icon.Text = text.Length > 127 ? text[..127] : text;
    }

    public void Balloon(string text, bool error = false)
    {
        _icon.ShowBalloonTip(4000, "TrayDictate", text, error ? ToolTipIcon.Error : ToolTipIcon.Info);
    }

    public static void OpenConfig()
    {
        try { Process.Start(new ProcessStartInfo(AppPaths.Config) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception)
        {
            // .conf usually has no file association; Notepad is always there.
            Process.Start(new ProcessStartInfo("notepad.exe", $"\"{AppPaths.Config}\"") { UseShellExecute = true });
        }
    }

    static void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
