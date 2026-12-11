namespace TrayDictate.Delivery;

/// <summary>What the text processor asks a target to do, in order.</summary>
abstract record Output;
sealed record TextOut(string Text) : Output;
sealed record NewLineOut : Output;
sealed record KeyOut(string Key) : Output;

interface ITarget
{
    string Label { get; }
    /// <summary>False once the window or console behind it is gone.</summary>
    bool IsAlive { get; }
    /// <summary>Called on the UI thread. Returns false if nothing could be delivered (the caller falls back).</summary>
    bool Deliver(IReadOnlyList<Output> outputs);
}

static class Outputs
{
    /// <summary>Flattens outputs to plain text, for clipboard paste and fallbacks.</summary>
    public static string ToPlainText(IEnumerable<Output> outputs, string newline) =>
        string.Concat(outputs.Select(o => o switch
        {
            TextOut t => t.Text,
            NewLineOut => newline,
            KeyOut { Key: "Tab" } => "\t",
            _ => "",
        }));
}
