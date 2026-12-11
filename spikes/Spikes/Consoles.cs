using System.Diagnostics;
using System.Text;
using static Spikes.Native;

namespace Spikes;

record ConsoleInfo(uint[] Pids, string Title, IntPtr ConsoleHwnd, IntPtr OwnerHwnd, string ScreenText)
{
    public string Key => string.Join(",", Pids.OrderBy(p => p));
}

static class Consoles
{
    // Attaching is process-wide, so every attach must go through this lock.
    static readonly object Gate = new();

    public static T WithConsole<T>(uint pid, Func<T> body)
    {
        lock (Gate)
        {
            FreeConsole();
            if (!AttachConsole(pid)) throw new InvalidOperationException($"AttachConsole({pid}) failed: {System.Runtime.InteropServices.Marshal.GetLastWin32Error()}");
            try { return body(); }
            finally { FreeConsole(); }
        }
    }

    public static ConsoleInfo? Inspect(uint pid)
    {
        try
        {
            return WithConsole(pid, () =>
            {
                var list = new uint[64];
                var n = GetConsoleProcessList(list, 64);
                var sb = new StringBuilder(1024);
                GetConsoleTitleW(sb, 1024);
                var hwnd = GetConsoleWindow();
                // GW_OWNER: a ConPTY pseudo-window is owned by the hosting terminal's window.
                var owner = GetWindow(hwnd, 4);
                return new ConsoleInfo(list.Take((int)n).ToArray(), sb.ToString(), hwnd, owner, ReadScreen());
            });
        }
        catch { return null; }
    }

    static string ReadScreen()
    {
        var h = OpenConOut();
        if (h == new IntPtr(-1)) return "";
        try
        {
            if (!GetConsoleScreenBufferInfo(h, out var info)) return "";
            var w = info.Window;
            var width = info.Size.X;
            var sb = new StringBuilder();
            var line = new char[width];
            for (short y = w.Top; y <= w.Bottom; y++)
            {
                ReadConsoleOutputCharacterW(h, line, (uint)width, new COORD { X = 0, Y = y }, out var read);
                sb.AppendLine(new string(line, 0, (int)read).TrimEnd());
            }
            return sb.ToString().TrimEnd();
        }
        finally { CloseHandle(h); }
    }

    public static List<ConsoleInfo> All()
    {
        var seen = new Dictionary<string, ConsoleInfo>();
        var self = (uint)Environment.ProcessId;
        foreach (var p in Process.GetProcesses())
        {
            var pid = (uint)p.Id;
            if (pid == self || pid == 0 || pid == 4) continue;
            if (seen.Values.Any(c => c.Pids.Contains(pid))) continue;
            var info = Inspect(pid);
            if (info != null && info.Pids.Length > 0) seen[info.Key] = info;
        }
        return seen.Values.ToList();
    }

    public static string Describe(uint pid)
    {
        try { return Process.GetProcessById((int)pid).ProcessName; } catch { return "?"; }
    }

    public static void Write(uint pid, IEnumerable<INPUT_RECORD> records)
    {
        var recs = records.ToArray();
        WithConsole(pid, () =>
        {
            var h = OpenConIn();
            if (h == new IntPtr(-1)) throw new InvalidOperationException("CONIN$ open failed");
            try
            {
                if (!WriteConsoleInputW(h, recs, (uint)recs.Length, out var written))
                    throw new InvalidOperationException($"WriteConsoleInput failed: {System.Runtime.InteropServices.Marshal.GetLastWin32Error()}");
                return written;
            }
            finally { CloseHandle(h); }
        });
    }

    public static IEnumerable<INPUT_RECORD> Text(string s)
    {
        foreach (var c in s)
        {
            yield return Key(true, c);
            yield return Key(false, c);
        }
    }

    public static IEnumerable<INPUT_RECORD> Enter(bool shift)
    {
        var state = shift ? SHIFT_PRESSED : 0;
        yield return Key(true, '\r', 0x0D, state);
        yield return Key(false, '\r', 0x0D, state);
    }
}
