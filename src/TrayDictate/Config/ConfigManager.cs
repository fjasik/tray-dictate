using TrayDictate.App;

namespace TrayDictate.Config;

/// <summary>Owns the config file: writes defaults, loads, and reloads on save. Bad edits keep the last good settings.</summary>
sealed class ConfigManager : IDisposable
{
    readonly SynchronizationContext _ui;
    FileSystemWatcher? _watcher;
    System.Threading.Timer? _debounce;

    public Settings Current { get; private set; } = Settings.Defaults;

    /// <summary>Raised on the UI thread with the new settings.</summary>
    public event Action<Settings>? Changed;
    /// <summary>Raised on the UI thread with a user-facing message (errors and warnings).</summary>
    public event Action<string, bool>? Problem;

    public ConfigManager(SynchronizationContext ui) => _ui = ui;

    public void Start()
    {
        Directory.CreateDirectory(AppPaths.Root);
        var defaults = ConfigWriter.DefaultFile();
        if (!File.Exists(AppPaths.Config)) File.WriteAllText(AppPaths.Config, defaults);
        File.WriteAllText(AppPaths.ConfigDefaults, defaults);

        Reload(initial: true);

        _debounce = new System.Threading.Timer(_ => _ui.Post(_ => Reload(initial: false), null));
        _watcher = new FileSystemWatcher(AppPaths.Root, Path.GetFileName(AppPaths.Config))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
            EnableRaisingEvents = true,
        };
        // Editors save in bursts (truncate, write, rename); wait for the dust to settle.
        FileSystemEventHandler kick = (_, _) => _debounce.Change(500, Timeout.Infinite);
        _watcher.Changed += kick;
        _watcher.Created += kick;
        _watcher.Renamed += (_, _) => _debounce.Change(500, Timeout.Infinite);
    }

    void Reload(bool initial)
    {
        string text;
        try { text = ReadShared(AppPaths.Config); }
        catch (IOException e)
        {
            if (!File.Exists(AppPaths.Config)) { File.WriteAllText(AppPaths.Config, ConfigWriter.DefaultFile()); text = File.ReadAllText(AppPaths.Config); }
            else { Log.Warn($"config read failed: {e.Message}"); return; }
        }

        try
        {
            var settings = Settings.Build(ConfigParser.Parse(text));
            Current = settings;
            Log.Info(initial ? "config loaded" : "config reloaded");
            foreach (var w in settings.Warnings) { Log.Warn($"config {w}"); Problem?.Invoke($"Config: {w}", false); }
            Changed?.Invoke(settings);
        }
        catch (Exception e) when (e is ConfigException or FormatException)
        {
            Log.Warn($"config rejected: {e.Message}");
            Problem?.Invoke($"Config not applied, {e.Message}" + (initial ? "\nUsing defaults until it's fixed." : "\nThe previous settings stay in use."), true);
            if (initial) Changed?.Invoke(Current);
        }
    }

    static string ReadShared(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(fs);
        return reader.ReadToEnd();
    }

    public void Dispose()
    {
        _watcher?.Dispose();
        _debounce?.Dispose();
    }
}
