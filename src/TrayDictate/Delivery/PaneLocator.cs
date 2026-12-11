using System.Windows.Automation;
using TrayDictate.App;
using TrayDictate.Platform;

namespace TrayDictate.Delivery;

/// <summary>
/// Finds the console behind a terminal window. For Windows Terminal that means the focused pane: its visible
/// text (read through UI Automation) is matched against each candidate console's screen buffer (Phase 0, S3).
/// </summary>
static class PaneLocator
{
    const double MinScore = 0.3;

    public static ConsoleSession? Locate(IntPtr hwnd)
    {
        var cls = Native.ClassName(hwnd);
        if (cls == "ConsoleWindowClass")
            return Consoles.All().FirstOrDefault(c => c.ConsoleWindow == hwnd);
        if (cls != "CASCADIA_HOSTING_WINDOW_CLASS") return null;

        var candidates = Consoles.All().Where(c => c.HostWindow == hwnd || Native.GetAncestor(c.HostWindow, 3) == hwnd).ToList();
        if (candidates.Count <= 1) return candidates.FirstOrDefault();

        var paneText = FocusedPaneText();
        if (paneText == null) return null;
        var paneLines = Lines(paneText);
        var scored = candidates
            .Select(c => Consoles.Inspect(c.Pids[0], withText: true))
            .OfType<ConsoleSession>()
            .Select(c => (Session: c, Score: Score(Lines(c.ScreenText), paneLines)))
            .OrderByDescending(x => x.Score)
            .ToList();
        Log.Info($"pane match: {string.Join(", ", scored.Select(x => $"{ConsoleLabels.For(x.Session)}={x.Score:P0}"))}");
        return scored.Count > 0 && scored[0].Score >= MinScore ? scored[0].Session : null;
    }

    static string? FocusedPaneText()
    {
        try
        {
            var element = AutomationElement.FocusedElement;
            while (element != null && element.Current.ClassName != "TermControl")
                element = TreeWalker.ControlViewWalker.GetParent(element);
            if (element == null || !element.TryGetCurrentPattern(TextPattern.Pattern, out var pattern)) return null;
            return string.Join("\n", ((TextPattern)pattern).GetVisibleRanges().Select(r => r.GetText(-1)));
        }
        catch (ElementNotAvailableException) { return null; }
    }

    internal static HashSet<string> Lines(string text) =>
        text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 3).ToHashSet();

    internal static double Score(HashSet<string> console, HashSet<string> pane) =>
        console.Count == 0 || pane.Count == 0 ? 0 : console.Count(pane.Contains) / (double)Math.Max(console.Count, pane.Count);
}
