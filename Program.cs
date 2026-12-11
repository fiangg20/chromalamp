using System.Threading;
using System.Windows.Forms;

namespace Chromalamp;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var mutex = new Mutex(true, "Chromalamp.SingleInstance", out bool created);
        if (!created)
        {
            try
            {
                using var existing = EventWaitHandle.OpenExisting("Chromalamp.ShowWindow");
                existing.Set();
            }
            catch
            {
            }
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) => Log.Error($"Unexpected error: {e.Exception.Message}");
        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
        {
            if (e.ExceptionObject is Exception ex) Log.Error($"Unexpected error: {ex.Message}");
        };

        var settings = SettingsStore.Load();
        if (settings.StartWithWindows) Autostart.Set(true);

        bool trayArg = args.Any(a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
        bool hidden = trayArg || settings.StartMinimized;

        var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Chromalamp.ShowWindow");
        var form = new MainForm(settings, hidden);

        var waiter = new Thread(() =>
        {
            while (true)
            {
                showEvent.WaitOne();
                form.RequestShow();
            }
        })
        {
            IsBackground = true,
            Name = "Chromalamp.ShowWaiter"
        };
        waiter.Start();

        Application.Run(form);
    }
}
