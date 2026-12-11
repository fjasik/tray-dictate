namespace TrayDictate.App;

/// <summary>Daily log files, kept for 7 days. Transcript text is only logged when the user opts in.</summary>
static class Log
{
    static readonly object Gate = new();
    public static bool IncludeTranscripts { get; set; }

    public static void Init()
    {
        Directory.CreateDirectory(AppPaths.Logs);
        foreach (var f in Directory.GetFiles(AppPaths.Logs, "*.log"))
            if (File.GetLastWriteTime(f) < DateTime.Now.AddDays(-7)) TryDelete(f);
    }

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message, Exception? e = null) => Write("ERROR", e == null ? message : $"{message}: {e}");
    public static void Transcript(string text) { if (IncludeTranscripts) Write("TEXT", text); }

    static void Write(string level, string message)
    {
        var line = $"{DateTime.Now:HH:mm:ss.fff} {level,-5} {message}{Environment.NewLine}";
        lock (Gate)
        {
            try { File.AppendAllText(Path.Combine(AppPaths.Logs, $"{DateTime.Now:yyyy-MM-dd}.log"), line); }
            catch (IOException) { }
        }
    }

    static void TryDelete(string path) { try { File.Delete(path); } catch (IOException) { } }
}
