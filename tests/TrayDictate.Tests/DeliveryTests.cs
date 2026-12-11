using TrayDictate.Config;
using TrayDictate.Delivery;
using TrayDictate.Platform;
using Xunit;

namespace TrayDictate.Tests;

public class DeliveryTests
{
    static Settings With(string config) => Settings.Build(ConfigParser.Parse(config));

    static List<(char Char, ushort Vk, uint State)> KeyDowns(IReadOnlyList<Output> outputs, Settings s, string program) =>
        ConsoleTarget.Records(outputs, s, program)
            .Where(r => r.Key.bKeyDown == 1)
            .Select(r => (r.Key.UnicodeChar, r.Key.wVirtualKeyCode, r.Key.dwControlKeyState))
            .ToList();

    static bool IsPlainEnter((char Char, ushort Vk, uint State) k) => k.Vk == 0x0D && k.State == 0;

    [Fact]
    public void Text_becomes_one_key_down_and_up_per_character()
    {
        var records = ConsoleTarget.Records([new TextOut("zażółć")], Settings.Defaults, "claude");
        Assert.Equal(12, records.Count);
        Assert.Equal("zażółć", new string(records.Where(r => r.Key.bKeyDown == 1).Select(r => r.Key.UnicodeChar).ToArray()));
    }

    [Fact]
    public void Claude_gets_ctrl_j_for_new_lines()
    {
        var keys = KeyDowns([new TextOut("a"), new NewLineOut(), new TextOut("b\nc")], Settings.Defaults, "claude.exe.old.42");
        Assert.Equal(2, keys.Count(k => k.Vk == 0x4A && k.State == Consoles.LEFT_CTRL_PRESSED));
        Assert.DoesNotContain(keys, k => k.Vk == 0x0D);
    }

    [Fact]
    public void Powershell_gets_shift_enter_for_new_lines()
    {
        var keys = KeyDowns([new NewLineOut()], Settings.Defaults, "powershell");
        Assert.Equal([('\r', (ushort)0x0D, Consoles.SHIFT_PRESSED)], keys);
    }

    [Fact]
    public void Plain_enter_is_never_sent_by_default()
    {
        var s = With("[output]\nnewline = enter");
        var keys = KeyDowns([new NewLineOut(), new KeyOut("Enter"), new TextOut("x\r\n")], s, "pwsh");
        Assert.DoesNotContain(keys, IsPlainEnter);
    }

    [Fact]
    public void Plain_enter_only_when_allowed()
    {
        var s = With("[output]\nnewline = enter\nallow_enter = yes");
        var keys = KeyDowns([new NewLineOut(), new KeyOut("Enter")], s, "cmd");
        Assert.Equal(2, keys.Count(IsPlainEnter));
    }

    [Fact]
    public void Labels_drop_spinner_glyphs_and_old_exe_suffixes()
    {
        Assert.Equal("Huddle beacon", ConsoleLabels.CleanTitle("✳ Huddle beacon"));
        Assert.Equal("claude", ConsoleLabels.ShortName("claude.exe.old.1796680194439"));
    }

    [Fact]
    public void Pane_score_prefers_the_matching_screen()
    {
        var pane = PaneLocator.Lines("PS C:\\code> git status\nOn branch main\nnothing to commit");
        Assert.Equal(1.0, PaneLocator.Score(PaneLocator.Lines("PS C:\\code> git status\nOn branch main\nnothing to commit\n"), pane));
        Assert.Equal(0.0, PaneLocator.Score(PaneLocator.Lines("Claude Code v2\n> hello there"), pane));
    }
}
