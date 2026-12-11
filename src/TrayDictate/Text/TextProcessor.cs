using System.Text;
using TrayDictate.Config;
using TrayDictate.Delivery;
using TrayDictate.Stt;

namespace TrayDictate.Text;

/// <summary>Where a dictation left off in a target: what was typed last and whether the next word starts a sentence.</summary>
readonly record struct Tail(char LastChar, bool SentenceStart, bool NoSpaceNext);

/// <summary>
/// Turns committed phrases into outputs for one dictation: voice commands (only when set off by pauses,
/// Dragon-style), filler handling, spacing between phrases, and capitalisation.
/// </summary>
sealed class TextProcessor
{
    static readonly HashSet<string> FillerWords = new(StringComparer.OrdinalIgnoreCase) { "um", "uh", "erm", "er", "hmm", "mm", "uhm", "umm" };
    static readonly HashSet<string> AlwaysCapitalised = new(StringComparer.Ordinal) { "I", "I'm", "I'll", "I've", "I'd" };
    const string TrailingSoftPunctuation = ",;:";
    // Words that never take a comma in their own right; one after them is an artefact of the dropped filler.
    static readonly HashSet<string> NoCommaAfter = new(StringComparer.OrdinalIgnoreCase) { "and", "or", "but", "because", "the", "a", "an", "to", "of", "that", "with" };
    const string Openers = "([{";
    const string Closers = ")]}";

    readonly Settings _settings;
    readonly IReadOnlyList<(string[] Words, CommandAction Action)> _commands;
    readonly int _longestCommand;
    readonly HashSet<string> _keyterms;
    readonly HashSet<string> _openWraps = [];
    readonly StringBuilder _pending = new();
    readonly List<Output> _out = [];
    char _last;
    bool _sentenceStart;
    bool _noSpaceNext;
    bool _emittedAny;
    int _number;

    /// <param name="previous">Where an earlier dictation into this target ended (default: nothing typed yet).</param>
    public TextProcessor(Settings settings, Tail previous = default)
    {
        _settings = settings;
        _commands = settings.VoiceCommands
            ? settings.Commands.Select(c => (c.Key.Split(' '), c.Value)).OrderByDescending(c => c.Item1.Length).ToList()
            : [];
        _longestCommand = _commands.Count > 0 ? _commands[0].Words.Length : 0;
        _keyterms = new HashSet<string>(settings.Keyterms.SelectMany(k => k.Split(' ')), StringComparer.OrdinalIgnoreCase);
        _last = previous.LastChar;
        _sentenceStart = previous.LastChar == '\0' || previous.SentenceStart;
        _noSpaceNext = previous.NoSpaceNext;
    }

    /// <summary>Where this dictation ended, so the next one into the same target continues the spacing and capitals.</summary>
    public Tail End => new(_last, _sentenceStart, _noSpaceNext);

    public IReadOnlyList<Output> Process(Phrase phrase)
    {
        var words = phrase.Words.Count > 0
            ? phrase.Words.Where(w => w.Text.Trim().Length > 0).ToList()
            : phrase.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(t => new Word(t, 0, 0)).ToList();

        var firstWordOfPhrase = true;
        for (var i = 0; i < words.Count; i++)
        {
            if (IsEscape(words, i, out var literalLength))
            {
                for (var j = i + 1; j <= i + literalLength; j++) EmitWord(StripCommandPunctuation(words[j].Text, j == i + literalLength), ref firstWordOfPhrase);
                i += literalLength;
                continue;
            }

            if (MatchCommand(words, i) is { } command)
            {
                Command(command.Action);
                firstWordOfPhrase = false;
                i += command.Length - 1;
                continue;
            }

            var text = words[i].Text.Trim();
            if (_settings.Fillers != "keep" && FillerWords.Contains(Core(text)))
            {
                Filler(i + 1 < words.Count && FillerWords.Contains(Core(words[i + 1].Text)));
                continue;
            }

            // Scribe punctuates around a command it heard as words ("milk, new line."): drop the soft punctuation before it.
            if (i + 1 < words.Count && MatchCommand(words, i + 1) != null && TrailingSoftPunctuation.Contains(text[^1]))
                text = text[..^1];
            EmitWord(text, ref firstWordOfPhrase);
        }

        Flush();
        var result = _out.ToList();
        _out.Clear();
        return result;
    }

    // ---- commands ----

    sealed record Match(CommandAction Action, int Length);

    Match? MatchCommand(IReadOnlyList<Word> words, int i)
    {
        foreach (var (phrase, action) in _commands)
        {
            if (i + phrase.Length > words.Count) continue;
            var ok = true;
            for (var k = 0; k < phrase.Length && ok; k++) ok = Core(words[i + k].Text) == phrase[k];
            if (!ok || !PausedAround(words, i, phrase.Length)) continue;
            return new Match(action, phrase.Length);
        }
        return null;
    }

    bool PausedAround(IReadOnlyList<Word> words, int i, int length)
    {
        var end = i + length - 1;
        // Fillers don't count as speech here: "um, new line" said after a pause is still a command.
        var prev = i - 1;
        while (prev >= 0 && FillerWords.Contains(Core(words[prev].Text))) prev--;
        var before = prev < 0 || words[i].Start - words[prev].End >= _settings.PauseBefore.TotalSeconds;
        var after = end == words.Count - 1
                    || words[end + 1].Start - words[end].End >= _settings.PauseAfter.TotalSeconds
                    || ".,;:!?".Contains(words[end].Text.Trim()[^1]);
        return before && after;
    }

    bool IsEscape(IReadOnlyList<Word> words, int i, out int length)
    {
        length = 0;
        if (_commands.Count == 0 || Core(words[i].Text) != _settings.EscapeWord.ToLowerInvariant() || i + 1 >= words.Count) return false;
        for (var n = Math.Min(_longestCommand, words.Count - i - 1); n > 0; n--)
        {
            var candidate = string.Join(' ', words.Skip(i + 1).Take(n).Select(w => Core(w.Text)));
            if (_commands.Any(c => string.Join(' ', c.Words) == candidate)) { length = n; return true; }
        }
        return false;
    }

    static string StripCommandPunctuation(string text, bool last) => last ? text.Trim() : text.Trim().TrimEnd(',', '.');

    void Command(CommandAction action)
    {
        switch (action.Kind)
        {
            case CommandKind.NewLine:
                NewLine();
                break;
            case CommandKind.Paragraph:
                if (AtStart) { _sentenceStart = true; _noSpaceNext = true; break; }
                NewLine();
                NewLine(force: true);
                break;
            case CommandKind.Bullet:
                NewLine();
                Raw("- ");
                _noSpaceNext = true;
                _sentenceStart = true;
                break;
            case CommandKind.Numbered:
                NewLine();
                Raw($"{++_number}. ");
                _noSpaceNext = true;
                _sentenceStart = true;
                break;
            case CommandKind.Wrap:
                Wrap(action.Arg);
                break;
            case CommandKind.Text when action.Arg is "\"" or "'":
                Wrap(action.Arg);
                break;
            case CommandKind.Text when action.Arg.All(Openers.Contains):
                Space();
                Raw(action.Arg);
                _noSpaceNext = true;
                break;
            case CommandKind.Text when action.Arg.All(Closers.Contains):
                Raw(action.Arg);
                break;
            case CommandKind.Text:
                Space();
                Raw(action.Arg);
                break;
            case CommandKind.Key:
                Flush();
                _out.Add(new KeyOut(action.Arg));
                break;
        }
    }

    /// <summary>On/off pairs share one marker: the first use opens (hugs the next word), the second closes (hugs the previous).</summary>
    void Wrap(string marker)
    {
        if (_openWraps.Remove(marker))
        {
            Raw(marker);
            return;
        }
        Space();
        Raw(marker);
        _openWraps.Add(marker);
        _noSpaceNext = true;
    }

    void NewLine(bool force = false)
    {
        // A list item or line break as the very first thing shouldn't leave an empty line above it.
        if (!force && AtStart) { _sentenceStart = true; _noSpaceNext = true; return; }
        Flush();
        _out.Add(new NewLineOut());
        _last = '\n';
        _emittedAny = true;
        _sentenceStart = true;
        _noSpaceNext = true;
    }

    bool AtStart => !_emittedAny && _last is '\0' or '\n';

    // ---- fillers ----

    void Filler(bool anotherFollows)
    {
        if (anotherFollows) return;
        switch (_settings.Fillers)
        {
            case "remove":
                var pending = _pending.ToString();
                if (pending.EndsWith(',') && NoCommaAfter.Contains(Core(pending[(pending.LastIndexOf(' ') + 1)..]))) _pending.Length--;
                return;
            case "keep":
                return;
            case "dash":
                TrimSoftPunctuation();
                Space();
                Raw("—");
                return;
            case "ellipsis":
                TrimSoftPunctuation();
                Raw("…");
                return;
        }
    }

    void TrimSoftPunctuation()
    {
        if (_pending.Length > 0 && TrailingSoftPunctuation.Contains(_pending[^1])) _pending.Length--;
    }

    // ---- words, spacing, capitals ----

    void EmitWord(string text, ref bool firstWordOfPhrase)
    {
        if (text.Length == 0) return;
        text = Capitalise(text, firstWordOfPhrase);
        firstWordOfPhrase = false;
        if (!".,;:!?)]}".Contains(text[0])) Space();
        Raw(text);
        _sentenceStart = ".?!".Contains(text[^1]);
    }

    string Capitalise(string word, bool firstOfPhrase)
    {
        var letter = word.IndexOf(word.FirstOrDefault(char.IsLetter));
        if (letter < 0) return word;
        if (_sentenceStart)
            return word[..letter] + char.ToUpperInvariant(word[letter]) + word[(letter + 1)..];
        // Scribe capitalises every phrase's first word; mid-sentence that's usually wrong, unless it's a name.
        if (_settings.SmartCase && firstOfPhrase && char.IsUpper(word[letter])
            && word[(letter + 1)..].All(c => !char.IsUpper(c))
            && !AlwaysCapitalised.Contains(word.TrimEnd(',', '.', '?', '!', ';', ':'))
            && !_keyterms.Contains(Core(word)))
            return word[..letter] + char.ToLowerInvariant(word[letter]) + word[(letter + 1)..];
        return word;
    }

    void Space()
    {
        if (_noSpaceNext) { _noSpaceNext = false; return; }
        if (_last is '\0' or '\n' or ' ' or '\t') return;
        Raw(" ");
    }

    void Raw(string text)
    {
        if (text.Length == 0) return;
        _pending.Append(text);
        _last = text[^1];
        _emittedAny = true;
        if (text != " ") _noSpaceNext = false;
    }

    void Flush()
    {
        if (_pending.Length == 0) return;
        _out.Add(new TextOut(_pending.ToString()));
        _pending.Clear();
    }

    /// <summary>Lowercase word without surrounding punctuation, for matching.</summary>
    static string Core(string word)
    {
        var w = word.Trim();
        var start = 0;
        var end = w.Length;
        while (start < end && !char.IsLetterOrDigit(w[start])) start++;
        while (end > start && !char.IsLetterOrDigit(w[end - 1])) end--;
        return w[start..end].ToLowerInvariant();
    }
}
