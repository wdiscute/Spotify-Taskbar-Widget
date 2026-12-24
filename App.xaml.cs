using System.Windows;
using System.Windows.Threading;

namespace SpotifyTaskbar;

public partial class App : Application
{
    Mutex mutex;
    Widget widget;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        //single instance
        mutex = new Mutex(true, "SpotifyTaskbarWidget", out bool first);
        if (!first)
        {
            Shutdown();
            return;
        }

        EnsureWidget();
        DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => EnsureWidget();
        timer.Start();
    }

    //explorer restarts destroy the widget with the taskbar, make a new one
    void EnsureWidget()
    {
        if (widget != null && Native.IsWindow(widget.Handle)) return;
        if (Native.FindWindow("Shell_TrayWnd", null) == 0) return;

        widget?.Dispose();
        widget = new Widget();
        widget.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        widget?.Dispose();
        base.OnExit(e);
    }
}
