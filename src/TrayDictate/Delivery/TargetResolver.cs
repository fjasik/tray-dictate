using TrayDictate.App;
using TrayDictate.Config;
using TrayDictate.Platform;
using TrayDictate.Ui;

namespace TrayDictate.Delivery;

/// <summary>Decides where text goes when dictation starts. Phase 2: the window in front, via clipboard paste.</summary>
sealed class TargetResolver(TrayUi tray, Func<Settings> settings)
{
    public ITarget Resolve(Settings s) => ForWindow(Native.GetForegroundWindow());

    ClipboardTarget ForWindow(IntPtr hwnd)
    {
        var title = Native.WindowTitle(hwnd);
        var target = new ClipboardTarget(hwnd, title.Length > 0 ? title : "window in front", () => settings().RestoreClipboard, IsTerminalWindow(hwnd));
        target.LeftOnClipboard += _ => tray.Balloon("Couldn't switch to the target window, so the text is on your clipboard. Paste it with Ctrl+V.");
        return target;
    }

    public static bool IsTerminalWindow(IntPtr hwnd) =>
        Native.ClassName(hwnd) is "CASCADIA_HOSTING_WINDOW_CLASS" or "ConsoleWindowClass" or "PseudoConsoleWindow";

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
