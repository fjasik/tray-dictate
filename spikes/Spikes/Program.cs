using System.Diagnostics;
using System.Windows.Automation;
using Microsoft.Win32;
using Spikes;
using static Spikes.Native;

var cmd = args.FirstOrDefault() ?? "help";
switch (cmd)
{
    case "list":
        foreach (var c in Consoles.All())
        {
            var procs = string.Join(" ", c.Pids.Select(p => $"{Consoles.Describe(p)}({p})"));
            var owner = c.OwnerHwnd == IntPtr.Zero ? "-" : $"{c.OwnerHwnd:X}";
            Console.WriteLine($"[{c.Title}] owner={owner} procs: {procs}");
        }
        break;

    case "inject":
        Consoles.Write(uint.Parse(args[1]), Consoles.Text(args[2]));
        Console.WriteLine("written");
        break;

    case "newline":
        // Plain Enter is deliberately not offered here: the spike must never submit anything.
        Consoles.Write(uint.Parse(args[1]), Consoles.Text(args[2]).Concat(Consoles.Enter(shift: true)).Concat(Consoles.Text(args[3])));
        Console.WriteLine("written");
        break;

    case "read":
        Console.WriteLine(Consoles.Inspect(uint.Parse(args[1]))?.ScreenText ?? "(no console)");
        break;

    case "raw":
        Consoles.Write(uint.Parse(args[1]), Extra.Raw(args[2]));
        Console.WriteLine("written");
        break;

    case "locate":
        Locate();
        break;

    case "scribe":
        await Scribe.Run(int.Parse(args.ElementAtOrDefault(1) ?? "60"), args.Skip(2).ToArray());
        break;

    case "tray":
        Tray(int.Parse(args.ElementAtOrDefault(1) ?? "20"));
        break;

    default:
        Console.WriteLine("list | inject PID TEXT | newline PID A B | read PID | locate | tray SECONDS");
        break;
}

static void Locate()
{
    var fg = GetForegroundWindow();
    GetWindowThreadProcessId(fg, out var fgPid);
    Console.WriteLine($"foreground hwnd={fg:X} process={Consoles.Describe(fgPid)}");

    var focused = AutomationElement.FocusedElement;
    var term = focused;
    while (term != null && term.Current.ClassName != "TermControl")
        term = TreeWalker.ControlViewWalker.GetParent(term);
    if (term == null)
    {
        Console.WriteLine($"no TermControl above focused element ({focused?.Current.ClassName}/{focused?.Current.Name})");
        return;
    }
    Console.WriteLine($"TermControl name='{term.Current.Name}'");

    string uiaText = "";
    if (term.TryGetCurrentPattern(TextPattern.Pattern, out var tp))
        uiaText = string.Join("\n", ((TextPattern)tp).GetVisibleRanges().Select(r => r.GetText(-1)));

    var uiaLines = Lines(uiaText);
    var candidates = Consoles.All().Where(c => c.OwnerHwnd == fg || GetAncestor(c.OwnerHwnd, 3) == fg).ToList();
    Console.WriteLine($"{candidates.Count} console(s) owned by the foreground window");
    foreach (var c in candidates)
    {
        var lines = Lines(c.ScreenText);
        var score = lines.Count == 0 ? 0 : lines.Count(uiaLines.Contains) / (double)Math.Max(lines.Count, uiaLines.Count);
        var procs = string.Join(" ", c.Pids.Select(p => $"{Consoles.Describe(p)}({p})"));
        Console.WriteLine($"  text-match={score:P0} title-match={(c.Title == term.Current.Name ? "yes" : "no")} [{c.Title}] {procs}");
    }
}

static HashSet<string> Lines(string s) =>
    s.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 3).ToHashSet();

static void Tray(int seconds)
{
    var exe = Environment.ProcessPath!;
    using var icon = new System.Windows.Forms.NotifyIcon { Icon = System.Drawing.SystemIcons.Information, Text = "TrayDictate spike", Visible = true };
    var deadline = DateTime.Now.AddSeconds(seconds);
    var promoted = false;
    while (DateTime.Now < deadline)
    {
        System.Windows.Forms.Application.DoEvents();
        if (!promoted) promoted = Promote(exe);
        Thread.Sleep(250);
    }
    Console.WriteLine(promoted ? "registry entry found and IsPromoted=1 set" : "no NotifyIconSettings entry appeared for this exe");
    icon.Visible = false;
}

static bool Promote(string exe)
{
    using var root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings");
    if (root == null) return false;
    foreach (var name in root.GetSubKeyNames())
    {
        using var k = Registry.CurrentUser.OpenSubKey($@"Control Panel\NotifyIconSettings\{name}", writable: true);
        if (k?.GetValue("ExecutablePath") is string p && string.Equals(p, exe, StringComparison.OrdinalIgnoreCase))
        {
            k.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
            Console.WriteLine($"entry {name}: IsPromoted set");
            return true;
        }
    }
    return false;
}

static class Extra
{
    // Raw key records for probing how a TUI interprets them.
    public static IEnumerable<INPUT_RECORD> Raw(string spec)
    {
        foreach (var part in spec.Split(','))
        {
            var (c, vk, state) = part switch
            {
                "esc" => ('\x1b', (ushort)0x1B, 0u),
                "ctrlj" => ('\n', (ushort)0x4A, 0x08u),
                "csiu-shift-enter" => ('\0', (ushort)0, 0u),
                _ => throw new ArgumentException(part),
            };
            if (part == "csiu-shift-enter")
            {
                foreach (var r in Consoles.Text("\x1b[13;2u")) yield return r;
                continue;
            }
            yield return Key(true, c, vk, state);
            yield return Key(false, c, vk, state);
        }
    }
}
