using System.Runtime.InteropServices;
using System.Windows;

namespace SteamIdler;

static class Program
{
    private const int AnyProcess = -1;

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);

    [STAThread]
    private static int Main(string[] args)
    {
        // Steam tracks one game per process, so the window starts a copy of this exe for each game.
        // The AppID reaches Steam through the environment; the argument only labels the process.
        if (args is [IdleWorker.Argument, _])
        {
            return IdleWorker.Run();
        }

        // The window may be hidden next to the clock, so starting again brings it back instead of opening a second one.
        using var openRequest = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\SteamIdler.Open", out var isFirst);
        if (!isFirst)
        {
            AllowSetForegroundWindow(AnyProcess);
            openRequest.Set();
            return 0;
        }

        var app = new Application();
        var window = new MainWindow();
        var listener = ThreadPool.RegisterWaitForSingleObject(
            openRequest, (_, _) => app.Dispatcher.BeginInvoke(new Action(window.Open)), null, Timeout.Infinite, executeOnlyOnce: false);
        var exitCode = app.Run(window);
        listener.Unregister(null);
        return exitCode;
    }
}
