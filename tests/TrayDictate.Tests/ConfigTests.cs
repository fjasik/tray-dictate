using System.Windows.Forms;
using TrayDictate.Config;
using TrayDictate.Delivery;
using TrayDictate.Input;
using TrayDictate.Text;
using Xunit;

namespace TrayDictate.Tests;

public class ConfigTests
{
    static Settings Load(string text) => Settings.Build(ConfigParser.Parse(text));

    [Fact]
    public void Generated_default_file_parses_to_the_defaults()
    {
        var parsed = ConfigParser.Parse(ConfigWriter.DefaultFile());
        Assert.Empty(parsed.Values);
        Assert.Empty(parsed.Keyterms);
        Assert.Empty(parsed.Warnings);
        var s = Settings.Build(parsed);
        Assert.Equal(Keys.F7, s.DictateKey.Key);
        Assert.False(s.AllowEnter);
    }

    [Fact]
    public void Uncommenting_every_default_line_gives_the_same_settings()
    {
        var uncommented = string.Join('\n', ConfigWriter.DefaultFile().Split('\n')
            .Select(l => Schema.All.Any(d => l.TrimEnd('\r') == $"# {d.Key} = {d.Default}") ? l[2..] : l));
        var s = Load(uncommented);
        foreach (var def in Schema.All)
            Assert.Equal(Settings.Defaults[def.Id], s[def.Id]);
    }

    [Fact]
    public void Default_file_lists_every_setting_and_ends_with_keyterms()
    {
        var file = ConfigWriter.DefaultFile();
        foreach (var def in Schema.All) Assert.Contains($"# {def.Key} = {def.Default}", file);
        var lastSection = file.Split('\n').Last(l => l.StartsWith('['));
        Assert.Equal("[keyterms]", lastSection.TrimEnd('\r'));
    }

    [Fact]
    public void Values_override_defaults()
    {
        var s = Load("[hotkeys]\ndictate = Ctrl+Alt+D\nmode = hold\n[recording]\nmax_duration = 0\n[elevenlabs]\nphrase_pause = 800ms");
        Assert.Equal(new KeyChord(Mods.Ctrl | Mods.Alt, Keys.D, 0), s.DictateKey);
        Assert.True(s.HoldMode);
        Assert.Equal(TimeSpan.Zero, s.MaxDuration);
        Assert.Equal(TimeSpan.FromMilliseconds(800), s.PhrasePause);
    }

    [Fact]
    public void Bad_value_reports_its_line()
    {
        var e = Assert.Throws<ConfigException>(() => ConfigParser.Parse("[general]\n\nstart_with_windows = maybe"));
        Assert.Equal(3, e.Line);
        Assert.Contains("yes or no", e.Message);
    }

    [Theory]
    [InlineData("[elevenlabs]\napi_key = sk_123")]
    [InlineData("[profile x]\nelevenlabs.api_key = sk_123")]
    public void Api_key_in_config_is_refused(string text)
    {
        var e = Assert.Throws<ConfigException>(() => ConfigParser.Parse(text));
        Assert.Contains("Set API key", e.Message);
    }

    [Fact]
    public void Unknown_key_is_a_warning_not_an_error()
    {
        var parsed = ConfigParser.Parse("[general]\nshiny = yes");
        Assert.Single(parsed.Warnings);
    }

    [Fact]
    public void Out_of_range_duration_is_rejected()
    {
        Assert.Throws<ConfigException>(() => ConfigParser.Parse("[elevenlabs]\nphrase_pause = 5s"));
    }

    [Fact]
    public void Active_profile_overrides_sections()
    {
        var s = Load("[general]\nactive_profile = polish\n[text]\nfillers = keep\n[profile polish]\nelevenlabs.language = pl\ntext.fillers = ellipsis");
        Assert.Equal("pl", s.Language);
        Assert.Equal("ellipsis", s.Fillers);
    }

    [Fact]
    public void Profiles_only_apply_when_active()
    {
        var s = Load("[profile polish]\nelevenlabs.language = pl");
        Assert.Equal("en", s.Language);
    }

    [Fact]
    public void Missing_active_profile_is_an_error()
    {
        Assert.Throws<ConfigException>(() => Load("[general]\nactive_profile = nope"));
    }

    [Fact]
    public void Commands_can_be_added_changed_and_switched_off()
    {
        var s = Load("[commands]\nnew line = off\nsmiley face = text:\":)\"\nNext   Item = numbered");
        Assert.False(s.Commands.ContainsKey("new line"));
        Assert.Equal(new CommandAction(CommandKind.Text, ":)"), s.Commands["smiley face"]);
        Assert.Equal(CommandKind.Numbered, s.Commands["next item"].Kind);
        Assert.Equal(CommandKind.Paragraph, s.Commands["new paragraph"].Kind);
    }

    [Fact]
    public void Bad_command_action_is_rejected()
    {
        Assert.Throws<ConfigException>(() => ConfigParser.Parse("[commands]\nfoo = explode"));
    }

    [Fact]
    public void Keyterms_take_every_line_until_the_end()
    {
        var s = Load("[keyterms]\n# comment\nHuddle\nPingwin = the penguin\n  Qorvo  \nhuddle");
        Assert.Equal(["Huddle", "Pingwin = the penguin", "Qorvo"], s.Keyterms);
    }

    [Theory]
    [InlineData("600ms", 0.6)]
    [InlineData("0.6s", 0.6)]
    [InlineData("2m", 120)]
    [InlineData("45", 45)]
    public void Durations_parse(string raw, double seconds) =>
        Assert.Equal(seconds, Durations.Parse(raw).TotalSeconds, 6);

    [Theory]
    [InlineData("F7", 0, Keys.F7, 0)]
    [InlineData("ctrl+shift+f7", 3, Keys.F7, 0)]
    [InlineData("Mouse5", 0, Keys.None, 5)]
    [InlineData("Alt+1", 4, Keys.D1, 0)]
    public void Hotkeys_parse(string raw, int mods, Keys key, int mouse) =>
        Assert.Equal(new KeyChord((Mods)mods, key, mouse), KeyChord.Parse(raw));

    [Theory]
    [InlineData("Ctrl")]
    [InlineData("Hyper+F7")]
    [InlineData("F99")]
    public void Bad_hotkeys_are_rejected(string raw) => Assert.Throws<FormatException>(() => KeyChord.Parse(raw));

    [Fact]
    public void Target_rules_parse_and_match()
    {
        var rule = TargetRule.Parse("process:claude & folder:C:\\code\\huddle\\ & title:*beacon*");
        Assert.True(rule.Matches(["powershell", "claude.exe.old.123"], "Huddle beacon work", "c:\\code\\huddle"));
        Assert.False(rule.Matches(["powershell"], "Huddle beacon work", "C:\\code\\huddle"));
        Assert.False(rule.Matches(["claude"], "other", "C:\\code\\huddle"));
        Assert.True(TargetRule.Parse("active").IsActive);
        Assert.Throws<FormatException>(() => TargetRule.Parse("window:foo"));
    }
}
