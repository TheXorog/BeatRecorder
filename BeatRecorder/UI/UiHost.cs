using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace BeatRecorder.UI;

internal class UiHost
{
    private readonly Program program;

    internal InfoWindow Info { get; set; }

    public UiHost(Program program) => this.program = program;

    /// <summary>
    /// Blocks until the info window is closed. Has to run on the main thread.
    /// </summary>
    internal void Run(string[] args)
    {
        App.Program = this.program;

        _ = AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .StartWithClassicDesktopLifetime(args);
    }

    internal void ShowSettings(bool required = false)
        => Dispatcher.UIThread.Post(() =>
        {
            if (this.Info is null)
                return;

            this.Info.OpenSettings(required);
        });

    internal static void Restart()
    {
        // Start first, the single instance check of the new process waits a second before looking
        _ = Process.Start(Environment.ProcessPath);
        Thread.Sleep(500);
        Environment.Exit(0);
    }
}
