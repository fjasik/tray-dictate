using System.Runtime.InteropServices;
using System.Text;

namespace Spikes;

static class Native
{
    public const uint ATTACH_PARENT_PROCESS = 0xFFFFFFFF;
    const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
    const uint FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3;
    public const ushort KEY_EVENT = 1;
    public const uint SHIFT_PRESSED = 0x10;

    [DllImport("kernel32", SetLastError = true)] public static extern bool AttachConsole(uint pid);
    [DllImport("kernel32", SetLastError = true)] public static extern bool FreeConsole();
    [DllImport("kernel32", SetLastError = true)] public static extern uint GetConsoleProcessList([Out] uint[] list, uint count);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern uint GetConsoleTitleW(StringBuilder sb, uint size);
    [DllImport("kernel32")] public static extern IntPtr GetConsoleWindow();
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
    [DllImport("kernel32", SetLastError = true)] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32", SetLastError = true)]
    public static extern bool WriteConsoleInputW(IntPtr h, [In] INPUT_RECORD[] recs, uint n, out uint written);
    [DllImport("kernel32", SetLastError = true)]
    public static extern bool GetConsoleScreenBufferInfo(IntPtr h, out CONSOLE_SCREEN_BUFFER_INFO info);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool ReadConsoleOutputCharacterW(IntPtr h, [Out] char[] buf, uint len, COORD at, out uint read);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

    public static IntPtr OpenConIn() => CreateFileW("CONIN$", GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
    public static IntPtr OpenConOut() => CreateFileW("CONOUT$", GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);

    [StructLayout(LayoutKind.Sequential)] public struct COORD { public short X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SMALL_RECT { public short Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    public struct CONSOLE_SCREEN_BUFFER_INFO { public COORD Size, Cursor; public ushort Attr; public SMALL_RECT Window; public COORD MaxSize; }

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

    public static INPUT_RECORD Key(bool down, char c, ushort vk = 0, uint state = 0) => new()
    {
        EventType = KEY_EVENT,
        Key = new KEY_EVENT_RECORD { bKeyDown = down ? 1 : 0, wRepeatCount = 1, wVirtualKeyCode = vk, UnicodeChar = c, dwControlKeyState = state },
    };
}
