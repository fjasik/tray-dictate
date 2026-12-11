using System.Runtime.InteropServices;
using System.Windows.Forms;
using static TrayDictate.Platform.Native;

namespace TrayDictate.Input;

/// <summary>
/// Global hotkeys via low-level hooks (RegisterHotKey can't report key release, which hold-to-talk needs,
/// and can't see mouse side buttons). Matched keys are swallowed. Callbacks are posted to the UI thread
/// because Windows drops hooks that take too long to return.
/// </summary>
sealed class HotkeyHook : IDisposable
{
    sealed record Binding(KeyChord Chord, Action OnDown, Action? OnUp);

    readonly SynchronizationContext _ui;
    readonly HookProc _keyboardProc, _mouseProc;
    readonly List<Binding> _bindings = [];
    readonly HashSet<Binding> _held = [];
    IntPtr _keyboardHook, _mouseHook;

    /// <summary>While set, gets first look at every key-down; return true to swallow it (used for Esc while picking).</summary>
    public Func<Keys, bool>? KeyFilter { get; set; }
    /// <summary>Raised (on the UI thread) on every left-button release; used to detect "click into the pane".</summary>
    public event Action? LeftClick;

    public HotkeyHook(SynchronizationContext ui)
    {
        _ui = ui;
        _keyboardProc = KeyboardProc;
        _mouseProc = MouseProc;
    }

    public void Bind(KeyChord chord, Action onDown, Action? onUp = null) => _bindings.Add(new(chord, onDown, onUp));

    public void Clear()
    {
        _bindings.Clear();
        _held.Clear();
    }

    public void Install()
    {
        Uninstall();
        var module = GetModuleHandleW(null);
        _keyboardHook = SetWindowsHookExW(WH_KEYBOARD_LL, _keyboardProc, module, 0);
        _mouseHook = SetWindowsHookExW(WH_MOUSE_LL, _mouseProc, module, 0);
        if (_keyboardHook == IntPtr.Zero || _mouseHook == IntPtr.Zero)
            throw new InvalidOperationException($"Couldn't install keyboard/mouse hooks (error {Marshal.GetLastWin32Error()}).");
    }

    public void Uninstall()
    {
        if (_keyboardHook != IntPtr.Zero) UnhookWindowsHookEx(_keyboardHook);
        if (_mouseHook != IntPtr.Zero) UnhookWindowsHookEx(_mouseHook);
        _keyboardHook = _mouseHook = IntPtr.Zero;
        _held.Clear();
    }

    static Mods CurrentMods()
    {
        static bool Down(Keys k) => (GetAsyncKeyState((int)k) & 0x8000) != 0;
        var m = Mods.None;
        if (Down(Keys.ControlKey)) m |= Mods.Ctrl;
        if (Down(Keys.ShiftKey)) m |= Mods.Shift;
        if (Down(Keys.Menu)) m |= Mods.Alt;
        if (Down(Keys.LWin) || Down(Keys.RWin)) m |= Mods.Win;
        return m;
    }

    IntPtr KeyboardProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            var key = (Keys)info.vkCode;
            var msg = (int)wParam;
            var down = msg is WM_KEYDOWN or WM_SYSKEYDOWN;
            var up = msg is WM_KEYUP or WM_SYSKEYUP;
            if (down && KeyFilter is { } filter && filter(key)) return 1;
            if (Handle(b => !b.Chord.IsMouse && b.Chord.Key == key, down, up)) return 1;
        }
        return CallNextHookEx(_keyboardHook, code, wParam, lParam);
    }

    IntPtr MouseProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            var msg = (int)wParam;
            if (msg == WM_LBUTTONUP && LeftClick is { } click) _ui.Post(_ => click(), null);
            if (msg is WM_XBUTTONDOWN or WM_XBUTTONUP)
            {
                var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                var button = (info.mouseData >> 16) == 1 ? 4 : 5;
                if (Handle(b => b.Chord.MouseButton == button, msg == WM_XBUTTONDOWN, msg == WM_XBUTTONUP)) return 1;
            }
        }
        return CallNextHookEx(_mouseHook, code, wParam, lParam);
    }

    bool Handle(Func<Binding, bool> isKey, bool down, bool up)
    {
        if (up)
        {
            var released = _held.FirstOrDefault(isKey);
            if (released == null) return false;
            _held.Remove(released);
            if (released.OnUp is { } onUp) _ui.Post(_ => onUp(), null);
            return true;
        }
        if (!down) return false;
        // Key repeat: the key is already held, keep swallowing without re-firing.
        if (_held.Any(isKey)) return true;
        var mods = CurrentMods();
        var match = _bindings.Where(isKey).FirstOrDefault(b => b.Chord.Modifiers == mods);
        if (match == null)
        {
            if (_bindings.Any(isKey)) App.Log.Info($"hotkey key pressed with modifiers {mods}; no binding for that combination");
            return false;
        }
        _held.Add(match);
        _ui.Post(_ => match.OnDown(), null);
        return true;
    }

    public void Dispose() => Uninstall();
}
