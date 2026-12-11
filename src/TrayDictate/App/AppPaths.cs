namespace TrayDictate.App;

static class AppPaths
{
    public static string Root { get; } = Environment.GetEnvironmentVariable("TRAYDICTATE_HOME")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrayDictate");

    public static string Config => Path.Combine(Root, "tray-dictate.conf");
    public static string ConfigDefaults => Path.Combine(Root, "tray-dictate.conf.defaults");
    public static string State => Path.Combine(Root, "state.json");
    public static string Logs => Path.Combine(Root, "logs");
}
