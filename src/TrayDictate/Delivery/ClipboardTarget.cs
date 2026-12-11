using System.Windows.Forms;
using TrayDictate.App;
using TrayDictate.Platform;

namespace TrayDictate.Delivery;

/// <summary>
/// Pastes into an ordinary window: puts the text on the clipboard, brings the window forward and sends Ctrl+V,
/// then puts the user's clipboard back. Needs focus, so it's the fallback for anything that isn't a console.
/// </summary>
sealed class ClipboardTarget(IntPtr hwnd, string label, Func<bool> restoreClipboard, bool isTerminal) : ITarget
{
    public string Label { get; } = label;
    public IntPtr Window { get; } = hwnd;
    public bool IsAlive => Native.IsWindow(Window);

    /// <summary>Raised when the window couldn't be brought forward and the text was left on the clipboard instead.</summary>
    public event Action<string>? LeftOnClipboard;

    public bool Deliver(IReadOnlyList<Output> outputs)
    {
        // Pasting a newline into a terminal would run the line, so terminals get spaces instead.
        var text = Outputs.ToPlainText(outputs, isTerminal ? " " : Environment.NewLine);
        if (text.Length == 0) return true;

        var saved = restoreClipboard() ? Snapshot() : null;
        if (!SetClipboard(text)) return false;

        if (!IsAlive || !Native.BringToFront(Window))
        {
            Log.Warn($"couldn't bring \"{Label}\" forward; text left on the clipboard");
            LeftOnClipboard?.Invoke(text);
            return true;
        }

        // Release only modifiers that are really down: a stray Alt-up would open the target's menu bar.
        var keys = new List<(ushort, bool)>();
        foreach (ushort mod in new ushort[] { 0x10, 0x12, 0x5B, 0x5C })
            if ((Native.GetAsyncKeyState(mod) & 0x8000) != 0) keys.Add((mod, true));
        keys.AddRange([(0x11, false), (0x56, false), (0x56, true), (0x11, true)]);
        Native.SendKeys([.. keys]);
        Log.Info($"pasted {text.Length} chars into \"{Label}\"");

        if (saved != null)
        {
            var timer = new System.Windows.Forms.Timer { Interval = 400 };
            timer.Tick += (_, _) =>
            {
                timer.Dispose();
                // Don't clobber something the user copied in the meantime.
                if (Clipboard.ContainsText() && Clipboard.GetText() == text) Restore(saved);
            };
            timer.Start();
        }
        return true;
    }

    static bool SetClipboard(string text)
    {
        // Other apps briefly lock the clipboard; a few quick retries cover it.
        for (var i = 0; i < 5; i++)
        {
            try { Clipboard.SetText(text); return true; }
            catch (System.Runtime.InteropServices.ExternalException) { Thread.Sleep(30); }
        }
        Log.Warn("clipboard is locked by another app");
        return false;
    }

    static DataObject? Snapshot()
    {
        try
        {
            var current = Clipboard.GetDataObject();
            if (current == null) return null;
            var copy = new DataObject();
            foreach (var format in new[] { DataFormats.UnicodeText, DataFormats.Text, DataFormats.Rtf, DataFormats.Html, DataFormats.Bitmap, DataFormats.FileDrop })
                if (current.GetDataPresent(format) && current.GetData(format) is { } data) copy.SetData(format, data);
            return copy.GetFormats().Length > 0 ? copy : null;
        }
        catch (System.Runtime.InteropServices.ExternalException) { return null; }
    }

    static void Restore(DataObject saved)
    {
        try { Clipboard.SetDataObject(saved, copy: true); }
        catch (System.Runtime.InteropServices.ExternalException) { Log.Warn("couldn't restore the clipboard"); }
    }
}
