using TrayDictate.Config;
using TrayDictate.Delivery;
using TrayDictate.Stt;
using TrayDictate.Text;
using Xunit;

namespace TrayDictate.Tests;

public class TextProcessorTests
{
    /// <summary>Builds a phrase like Scribe's: words 60 ms apart, and 400 ms apart where the text has " | ".</summary>
    static Phrase P(string spoken)
    {
        var words = new List<Word>();
        var t = 0.0;
        foreach (var token in spoken.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (token == "|") { t += 0.34; continue; }
            words.Add(new Word(token, t, t + 0.25));
            t += 0.31;
        }
        return new Phrase(string.Join(' ', words.Select(w => w.Text)), words);
    }

    static string Run(string config, params string[] phrases) => Run(config, default, phrases);

    static string Run(string config, Tail tail, params string[] phrases) => Run(new TextProcessor(Settings.Build(ConfigParser.Parse(config)), tail), phrases);

    static string Run(TextProcessor processor, params string[] phrases)
    {
        return string.Concat(phrases.SelectMany(p => processor.Process(P(p))).Select(o => o switch
        {
            TextOut x => x.Text,
            NewLineOut => "⏎",
            KeyOut k => $"<{k.Key}>",
            _ => "",
        }));
    }

    [Fact]
    public void Phrases_are_joined_with_single_spaces() =>
        Assert.Equal("Hello there. How are you?", Run("", "Hello there.", "How are you?"));

    [Fact]
    public void Command_between_pauses_becomes_formatting() =>
        Assert.Equal("Eggs and milk⏎Whatever.", Run("", "Eggs and milk, | new line, | whatever."));

    [Fact]
    public void Command_words_said_in_one_breath_stay_words() =>
        Assert.Equal("We need a new line of products for next year.", Run("", "We need a new line of products for next year."));

    [Fact]
    public void Command_as_its_own_phrase_works_even_after_a_filler() =>
        Assert.Equal("Shopping list.⏎Eggs.", Run("", "Shopping list.", "Um, new line.", "Eggs."));

    [Fact]
    public void Bullets_build_a_list_without_a_blank_first_line() =>
        Assert.Equal("- Eggs⏎- Milk.", Run("", "Next item | eggs, | next item | milk."));

    [Fact]
    public void Bullets_after_text_start_on_a_new_line() =>
        Assert.Equal("Shopping list⏎- Eggs⏎- Milk", Run("", "Shopping list, | next element | eggs | next element | milk"));

    [Fact]
    public void Numbered_items_count_up() =>
        Assert.Equal("1. One⏎2. Two", Run("", "Numbered item | one | numbered item | two"));

    [Fact]
    public void Wrap_commands_hug_the_words_between_them() =>
        Assert.Equal("This is *important* okay.", Run("", "This is | italics on | important | italics off | okay."));

    [Fact]
    public void Quotes_open_and_close() =>
        Assert.Equal("He said \"hello\" twice.", Run("", "He said | open quote | hello | close quote | twice."));

    [Fact]
    public void Brackets_hug_their_content() =>
        Assert.Equal("See (the docs) first.", Run("", "See | open paren | the docs | close paren | first."));

    [Fact]
    public void Escape_word_types_the_command_words() =>
        Assert.Equal("Type new line please.", Run("", "Type | literal new line | please."));

    [Fact]
    public void Plan_example_formats_as_a_list_and_italics() =>
        Assert.Equal("Shopping list⏎- Eggs⏎- Milk⏎⏎*Done*",
            Run("", "Shopping list, | next item | eggs, | next item | milk, | new paragraph, | italics on, | done, | italics off."));

    [Fact]
    public void Commands_can_be_switched_off() =>
        Assert.Equal("Eggs and milk, new line, whatever.", Run("[voice_commands]\nenabled = no", "Eggs and milk, | new line, | whatever."));

    [Fact]
    public void Custom_text_command() =>
        Assert.Equal("Nice :)", Run("[commands]\nsmiley = text:\":)\"", "Nice | smiley"));

    [Fact]
    public void Key_commands_pass_through() =>
        Assert.Equal("Done<Tab>", Run("[commands]\ntab key = key:Tab", "Done | tab key"));

    [Theory]
    [InlineData("remove", "So, I was testing it, and it worked.")]
    [InlineData("keep", "So, um, I was testing it, and, uh, it worked.")]
    [InlineData("dash", "So — I was testing it, and — it worked.")]
    [InlineData("ellipsis", "So… I was testing it, and… it worked.")]
    public void Filler_modes(string mode, string expected) =>
        Assert.Equal(expected, Run($"[text]\nfillers = {mode}", "So, um, I was testing it, and, uh, it worked."));

    [Fact]
    public void Repeated_fillers_collapse() =>
        Assert.Equal("Well… okay.", Run("[text]\nfillers = ellipsis", "Well, um, uh, okay."));

    [Fact]
    public void Smart_case_lowercases_a_phrase_that_continues_a_sentence() =>
        Assert.Equal("I was thinking that we could go.", Run("", "I was thinking", "That we could go."));

    [Fact]
    public void Smart_case_keeps_I_and_keyterms() =>
        Assert.Equal("Tell it to Pingwin and I will wait.", Run("[keyterms]\nPingwin", "Tell it to", "Pingwin and", "I will wait."));

    [Fact]
    public void Smart_case_can_be_switched_off() =>
        Assert.Equal("I was thinking That we could go.", Run("[text]\nsmart_case = no", "I was thinking", "That we could go."));

    [Fact]
    public void Continues_after_an_earlier_dictation_with_a_space() =>
        Assert.Equal(" Hello again.", Run("", new Tail('.', true, false), "Hello again."));

    [Fact]
    public void A_new_dictation_after_a_bullet_fills_that_bullet()
    {
        var first = new TextProcessor(Settings.Defaults);
        Run(first, "Shopping list, | next item");
        Assert.Equal("Eggs", Run(new TextProcessor(Settings.Defaults, first.End), "eggs"));
    }

    [Fact]
    public void Capitalises_after_a_new_line() =>
        Assert.Equal("First⏎Second", Run("", "First | new line | second"));
}
