using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace TrayDictate.Platform;

/// <summary>One console: a conhost window or one Windows Terminal pane, with every process attached to it.</summary>
sealed record ConsoleSession(uint[] Pids, string Title, IntPtr ConsoleWindow, IntPtr HostWindow, string ScreenText)
{
    public string Key => string.Join(',', Pids.Order());

    /// <summary>The program the user thinks of as "running in" the console: Claude if present, else the newest process.</summary>
    public ProcessInfo? Main => Processes.FirstOrDefault(p => p.Name.StartsWith("claude", StringComparison.OrdinalIgnoreCase))
                                ?? Processes.OrderByDescending(p => p.Started).FirstOrDefault();

    public IReadOnlyList<ProcessInfo> Processes { get; init; } = [];
}

sealed record ProcessInfo(uint Pid, string Name, DateTime Started, string? Folder);

/// <summary>
/// Reads and writes other processes' consoles by briefly attaching to them. A process can be attached to
/// only one console at a time, so every attach goes through one lock.
/// </summary>
static class Consoles
{
    static readonly object Gate = new();
    static readonly HashSet<uint> NoConsole = [];
    // Kept in a field: the native side holds this delegate for the life of the process.
    static readonly CtrlHandler IgnoreCtrlEvents = _ => true;

    static Consoles()
    {
        // While attached we receive the target's Ctrl+C; without this the default handler would end TrayDictate.
        SetConsoleCtrlHandler(IgnoreCtrlEvents, true);
    }

    static T With<T>(uint pid, Func<T> body)
    {
        lock (Gate)
        {
            FreeConsole();
            if (!AttachConsole(pid)) throw new InvalidOperationException($"can't attach to the console of process {pid} (error {Marshal.GetLastWin32Error()})");
            try { return body(); }
            finally { FreeConsole(); }
        }
    }

    public static ConsoleSession? Inspect(uint pid, bool withText = true)
    {
        ConsoleSession session;
        try
        {
            session = With(pid, () =>
            {
                var list = new uint[64];
                var n = GetConsoleProcessList(list, (uint)list.Length);
                var title = new StringBuilder(1024);
                GetConsoleTitleW(title, (uint)title.Capacity);
                var hwnd = GetConsoleWindow();
                // A ConPTY pseudo-window is owned by the terminal window that hosts the pane.
                var owner = Native.GetWindow(hwnd, 4);
                var self = (uint)Environment.ProcessId;
                var pids = list.Take((int)n).Where(p => p != self).ToArray();
                return new ConsoleSession(pids, title.ToString(), hwnd, owner, withText ? ReadScreen() : "");
            });
        }
        catch (InvalidOperationException) { return null; }
        if (session.Pids.Length == 0) return null;
        return session with { Processes = session.Pids.Select(Describe).OfType<ProcessInfo>().ToList() };
    }

    /// <summary>All consoles on the desktop. Processes without a console are remembered, so later calls are quick.</summary>
    public static List<ConsoleSession> All(bool withText = false)
    {
        var found = new Dictionary<string, ConsoleSession>();
        var seen = new HashSet<uint>();
        var self = (uint)Environment.ProcessId;
        foreach (var p in Process.GetProcesses())
        {
            var pid = (uint)p.Id;
            p.Dispose();
            if (pid <= 4 || pid == self || seen.Contains(pid)) continue;
            lock (NoConsole) if (NoConsole.Contains(pid)) continue;
            var session = Inspect(pid, withText);
            if (session == null)
            {
                lock (NoConsole) NoConsole.Add(pid);
                continue;
            }
            seen.UnionWith(session.Pids);
            found[session.Key] = session;
        }
        return found.Values.ToList();
    }

    public static bool IsAlive(uint pid)
    {
        var h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return false;
        try { return GetExitCodeProcess(h, out var code) && code == STILL_ACTIVE; }
        finally { CloseHandle(h); }
    }

    public static void Write(uint pid, INPUT_RECORD[] records)
    {
        With(pid, () =>
        {
            var h = CreateFileW("CONIN$", GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
            if (h == new IntPtr(-1)) throw new InvalidOperationException("can't open the console's input");
            try
            {
                if (!WriteConsoleInputW(h, records, (uint)records.Length, out _))
                    throw new InvalidOperationException($"writing console input failed (error {Marshal.GetLastWin32Error()})");
                return 0;
            }
            finally { CloseHandle(h); }
        });
    }

    static string ReadScreen()
    {
        var h = CreateFileW("CONOUT$", GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if (h == new IntPtr(-1)) return "";
        try
        {
            if (!GetConsoleScreenBufferInfo(h, out var info)) return "";
            var sb = new StringBuilder();
            var line = new char[info.Size.X];
            for (var y = info.Window.Top; y <= info.Window.Bottom; y++)
            {
                ReadConsoleOutputCharacterW(h, line, (uint)line.Length, new COORD { X = 0, Y = y }, out var read);
                sb.Append(line, 0, (int)read).Append('\n');
            }
            return sb.ToString();
        }
        finally { CloseHandle(h); }
    }

    static ProcessInfo? Describe(uint pid)
    {
        try
        {
            using var p = Process.GetProcessById((int)pid);
            return new ProcessInfo(pid, p.ProcessName, p.StartTime, CurrentFolder(pid));
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return null; }
    }

    /// <summary>
    /// Another process's working folder isn't exposed by any API; it lives in its PEB
    /// (ProcessParameters → CurrentDirectory). Offsets are for 64-bit processes.
    /// </summary>
    static string? CurrentFolder(uint pid)
    {
        var h = OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_READ, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            var pbi = new PROCESS_BASIC_INFORMATION();
            if (NtQueryInformationProcess(h, 0, ref pbi, Marshal.SizeOf<PROCESS_BASIC_INFORMATION>(), out _) != 0) return null;
            var parameters = ReadPointer(h, pbi.PebBaseAddress + 0x20);
            if (parameters == IntPtr.Zero) return null;
            var lengthBuf = new byte[2];
            if (!ReadProcessMemory(h, parameters + 0x38, lengthBuf, 2, out _)) return null;
            var length = BitConverter.ToUInt16(lengthBuf);
            var buffer = ReadPointer(h, parameters + 0x38 + 8);
            if (length == 0 || buffer == IntPtr.Zero) return null;
            var chars = new byte[length];
            if (!ReadProcessMemory(h, buffer, chars, length, out _)) return null;
            var folder = Encoding.Unicode.GetString(chars).TrimEnd('\\');
            return folder.Length == 2 && folder[1] == ':' ? folder + "\\" : folder;
        }
        finally { CloseHandle(h); }
    }

    static IntPtr ReadPointer(IntPtr process, IntPtr address)
    {
        var buf = new byte[8];
        return ReadProcessMemory(process, address, buf, 8, out _) ? (IntPtr)BitConverter.ToInt64(buf) : IntPtr.Zero;
    }

    // ---- input records ----

    public static INPUT_RECORD Key(bool down, char c, ushort vk = 0, uint state = 0) => new()
    {
        EventType = KEY_EVENT,
        Key = new KEY_EVENT_RECORD { bKeyDown = down ? 1 : 0, wRepeatCount = 1, wVirtualKeyCode = vk, UnicodeChar = c, dwControlKeyState = state },
    };

    public const uint SHIFT_PRESSED = 0x10, LEFT_CTRL_PRESSED = 0x08;
    const ushort KEY_EVENT = 1;

    [StructLayout(LayoutKind.Explicit, CharSet = CharSet.Unicode)]
    public struct KEY_EVENT_RECORD
    {
        [FieldOffset(0)] public int bKeyDown;
        [FieldOffset(4)] public ushort wRepeatCount;
        [FieldOffset(6)] public ushort wVirtualKeyCode;
        [FieldOffset(8)] public ushort wVirtualScanCode;
        [FieldOffset(10)] public char UnicodeChar;
        [FieldOffset(12)] public uint dwControlKeyState;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct INPUT_RECORD
    {
        [FieldOffset(0)] public ushort EventType;
        [FieldOffset(4)] public KEY_EVENT_RECORD Key;
    }

    // ---- interop ----

    const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000, FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3;
    const uint PROCESS_QUERY_INFORMATION = 0x400, PROCESS_VM_READ = 0x10, PROCESS_QUERY_LIMITED_INFORMATION = 0x1000, STILL_ACTIVE = 259;

    [StructLayout(LayoutKind.Sequential)] struct COORD { public short X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct SMALL_RECT { public short Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct CONSOLE_SCREEN_BUFFER_INFO { public COORD Size, Cursor; public ushort Attr; public SMALL_RECT Window; public COORD MaxSize; }
    [StructLayout(LayoutKind.Sequential)] struct PROCESS_BASIC_INFORMATION { public IntPtr ExitStatus, PebBaseAddress, AffinityMask, BasePriority, UniqueProcessId, InheritedFrom; }
    delegate bool CtrlHandler(uint type);

    [DllImport("kernel32", SetLastError = true)] static extern bool AttachConsole(uint pid);
    [DllImport("kernel32", SetLastError = true)] static extern bool FreeConsole();
    [DllImport("kernel32")] static extern bool SetConsoleCtrlHandler(CtrlHandler handler, bool add);
    [DllImport("kernel32", SetLastError = true)] static extern uint GetConsoleProcessList([Out] uint[] list, uint count);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern uint GetConsoleTitleW(StringBuilder sb, uint size);
    [DllImport("kernel32")] static extern IntPtr GetConsoleWindow();
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32", SetLastError = true)] static extern bool WriteConsoleInputW(IntPtr h, [In] INPUT_RECORD[] recs, uint n, out uint written);
    [DllImport("kernel32")] static extern bool GetConsoleScreenBufferInfo(IntPtr h, out CONSOLE_SCREEN_BUFFER_INFO info);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool ReadConsoleOutputCharacterW(IntPtr h, [Out] char[] buf, uint len, COORD at, out uint read);
    [DllImport("kernel32")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32")] static extern bool GetExitCodeProcess(IntPtr h, out uint code);
    [DllImport("kernel32")] static extern bool ReadProcessMemory(IntPtr h, IntPtr address, [Out] byte[] buffer, int size, out IntPtr read);
    [DllImport("ntdll")] static extern int NtQueryInformationProcess(IntPtr h, int cls, ref PROCESS_BASIC_INFORMATION info, int size, out int returned);
}
