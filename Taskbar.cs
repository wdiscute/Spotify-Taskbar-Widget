namespace SpotifyTaskbar;

//finds the free spot next to the tray and keeps the task buttons out of it
class Taskbar
{
    public nint Handle = Native.FindWindow("Shell_TrayWnd", null);
    nint tray;
    nint rebar;
    nint tasks;

    public Taskbar()
    {
        tray = Native.FindWindowEx(Handle, 0, "TrayNotifyWnd", null);
        rebar = Native.FindWindowEx(Handle, 0, "ReBarWindow32", null);
        tasks = Native.FindWindowEx(rebar, 0, "MSTaskSwWClass", null);
    }

    public double Scale => Native.GetDpiForWindow(Handle) / 96.0;

    public Native.Rect Bounds
    {
        get
        {
            Native.GetWindowRect(Handle, out Native.Rect r);
            return r;
        }
    }

    public int TrayLeft
    {
        get
        {
            Native.GetWindowRect(tray, out Native.Rect r);
            return r.Left;
        }
    }

    public void Reserve(int left)
    {
        ResizeTasks(left);
    }

    public void Release()
    {
        Native.GetWindowRect(rebar, out Native.Rect r);
        ResizeTasks(r.Right);
    }

    void ResizeTasks(int right)
    {
        if (!Native.GetWindowRect(tasks, out Native.Rect t)) return;
        if (t.Right == right) return;
        if (right <= t.Left) return;

        Native.GetWindowRect(rebar, out Native.Rect r);
        Native.SetWindowPos(tasks, 0, t.Left - r.Left, t.Top - r.Top, right - t.Left, t.Height,
            Native.NoZOrder | Native.NoActivate | Native.Async);
    }
}
