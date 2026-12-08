using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace BusStopRadarApp;

internal static class Program
{
    public const string AppVersion = "3.0.0";
    public const string GitHubRepo = "BlackMautz/TheBus-ModPack";

    [STAThread]
    static void Main(string[] args)
    {
        bool autoStarted = args.Any(a =>
            a.Equals("-AutoStarted", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--autostarted", StringComparison.OrdinalIgnoreCase));

        using var mutex = new Mutex(true, "Global\\TheBusStopRadarWinFormsMutex", out bool createdNew);
        if (!createdNew) return;

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(autoStarted));
    }
}
