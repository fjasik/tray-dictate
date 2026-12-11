using TrayDictate.Delivery;
using TrayDictate.Stt;

namespace TrayDictate.Text;

/// <summary>Turns committed phrases into outputs for one dictation. Phase 2: phrases joined with spaces.</summary>
sealed class TextProcessor
{
    bool _first = true;

    public IReadOnlyList<Output> Process(Phrase phrase)
    {
        var text = phrase.Text.Trim();
        if (text.Length == 0) return [];
        var output = _first ? text : " " + text;
        _first = false;
        return [new TextOut(output)];
    }
}
