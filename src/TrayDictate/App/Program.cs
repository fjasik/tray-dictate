using System.Windows.Forms;
using TrayDictate.Config;

namespace TrayDictate.App;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--print-default-config"))
        {
            using var stdout = new StreamWriter(Console.OpenStandardOutput(), new System.Text.UTF8Encoding(false));
            stdout.Write(ConfigWriter.DefaultFile());
            return 0;
        }

        using var instance = new SingleInstance();
        if (!instance.IsFirst)
        {
            instance.PingFirst();
            return 0;
        }

        Log.Init();
        Log.Info($"TrayDictate {typeof(Program).Assembly.GetName().Version} starting");
        Application.ThreadException += (_, e) => Log.Error("unhandled UI exception", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Error("unhandled exception", e.ExceptionObject as Exception);

        ApplicationConfiguration.Initialize();
        using var app = new TrayApp(instance);
        Application.Run(app);
        Log.Info("TrayDictate exiting");
        return 0;
    }
}
