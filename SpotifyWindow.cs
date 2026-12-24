using System.Diagnostics;

namespace SpotifyTaskbar;

//spotify's main window
static class SpotifyWindow
{
    static nint hidden;

    public static bool IsOpen => Find(false) != 0;

    //only hides the window, spotify keeps running in the tray
    public static void Hide()
    {
        nint hwnd = Find(false);
        if (hwnd == 0) return;

        hidden = hwnd;
        Native.ShowWindowAsync(hwnd, 0);
    }

    public static void Open()
    {
        nint hwnd = Find(true);
        if (hwnd == 0) hwnd = hidden;

        if (Native.IsWindow(hwnd))
            BringUp(hwnd);
        else
            Process.Start(new ProcessStartInfo("spotify:") { UseShellExecute = true });
    }

    static void BringUp(nint hwnd)
    {
        //restore if minimized, or just show
        Native.ShowWindow(hwnd, Native.IsIconic(hwnd) ? 9 : 5);
        Native.SetForegroundWindow(hwnd);
    }

    static nint Find(bool minimized)
    {
        HashSet<uint> pids = [];
        foreach (Process p in Process.GetProcessesByName("Spotify"))
        {
            pids.Add((uint)p.Id);
            p.Dispose();
        }

        nint hwnd = 0;
        while ((hwnd = Native.FindWindowEx(0, hwnd, "Chrome_WidgetWin_1", null)) != 0)
        {
            Native.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pids.Contains(pid) && Native.IsWindowVisible(hwnd) && (minimized || !Native.IsIconic(hwnd)) && Native.GetWindowTextLength(hwnd) > 0)
                return hwnd;
        }
        return 0;
    }
}
