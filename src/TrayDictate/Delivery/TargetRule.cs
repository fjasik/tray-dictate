using System.Text.RegularExpressions;

namespace TrayDictate.Delivery;

/// <summary>
/// A target description such as <c>process:claude &amp; folder:C:\code\huddle</c>.
/// <c>active</c> (no clauses) means "the window in front when dictation starts".
/// </summary>
sealed record TargetRule(string? Process, string? Title, string? Folder)
{
    public static readonly TargetRule Active = new(null, null, null);

    public bool IsActive => Process == null && Title == null && Folder == null;

    public static TargetRule Parse(string raw)
    {
        raw = raw.Trim();
        if (raw.Length == 0 || raw.Equals("active", StringComparison.OrdinalIgnoreCase)) return Active;
        string? process = null, title = null, folder = null;
        foreach (var clause in raw.Split('&', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var colon = clause.IndexOf(':');
            if (colon <= 0) throw new FormatException($"expected process:, title: or folder:, got \"{clause}\"");
            var value = clause[(colon + 1)..].Trim().Trim('"');
            if (value.Length == 0) throw new FormatException($"\"{clause}\" has no value");
            switch (clause[..colon].Trim().ToLowerInvariant())
            {
                case "process": process = value; break;
                case "title": title = value; break;
                case "folder": folder = value; break;
                default: throw new FormatException($"unknown rule \"{clause[..colon]}\" (process, title, folder)");
            }
        }
        return new(process, title, folder);
    }

    /// <summary>Process names match by prefix: Claude Code runs as claude.exe.old.N while it updates itself.</summary>
    public bool Matches(IEnumerable<string> processNames, string title, string? folder)
    {
        if (Process != null && !processNames.Any(p => p.StartsWith(Process, StringComparison.OrdinalIgnoreCase))) return false;
        if (Title != null && !Glob(Title).IsMatch(title)) return false;
        if (Folder != null && (folder == null || !SameFolder(Folder, folder))) return false;
        return true;
    }

    static Regex Glob(string pattern) =>
        new("^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase);

    static bool SameFolder(string a, string b) =>
        string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

    public override string ToString()
    {
        if (IsActive) return "active";
        var parts = new List<string>();
        if (Process != null) parts.Add($"process:{Process}");
        if (Title != null) parts.Add($"title:{Title}");
        if (Folder != null) parts.Add($"folder:{Folder}");
        return string.Join(" & ", parts);
    }
}
