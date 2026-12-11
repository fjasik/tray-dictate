using System.Globalization;
using System.Text.Json;

namespace TrayDictate.App;

/// <summary>Seconds dictated per day, kept in usage.json, for the tray menu's meter.</summary>
static class Usage
{
    static string FilePath => Path.Combine(AppPaths.Root, "usage.json");

    public static void Add(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero) return;
        var days = Load();
        var today = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        days[today] = days.GetValueOrDefault(today) + duration.TotalSeconds;
        // A year is plenty for a "this month" figure; the file never grows past that.
        foreach (var old in days.Keys.Order().SkipLast(400).ToList()) days.Remove(old);
        try { File.WriteAllText(FilePath, JsonSerializer.Serialize(days)); }
        catch (IOException e) { Log.Error("usage", e); }
    }

    /// <summary>Null until something has been dictated this month.</summary>
    public static string? Summary() => Summary(Load(), DateTime.Now);

    internal static string? Summary(Dictionary<string, double> days, DateTime now)
    {
        var today = days.GetValueOrDefault(now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        var month = days.Where(d => d.Key.StartsWith(now.ToString("yyyy-MM-", CultureInfo.InvariantCulture))).Sum(d => d.Value);
        if (month <= 0) return null;
        return $"Dictated: {Format(today)} today · {Format(month)} this month";
    }

    internal static string Format(double seconds) => seconds switch
    {
        < 60 => $"{seconds:0} s",
        < 3600 => $"{seconds / 60:0} min",
        _ => string.Create(CultureInfo.InvariantCulture, $"{seconds / 3600:0.0} h"),
    };

    static Dictionary<string, double> Load()
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, double>>(File.ReadAllText(FilePath)) ?? []; }
        catch (Exception e) when (e is IOException or JsonException) { return []; }
    }
}
