using System.Runtime.InteropServices;
using System.Text;

namespace SpotifyTaskbar;

static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
    }

    public const uint NoZOrder = 0x4;
    public const uint NoActivate = 0x10;
    public const uint Async = 0x4000;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern nint FindWindow(string cls, string title);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern nint FindWindowEx(nint parent, nint after, string cls, string title);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(nint hwnd, StringBuilder text, int max);

    [DllImport("user32.dll")]
    public static extern bool IsWindow(nint hwnd);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowTextLength(nint hwnd);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(nint hwnd, int command);

    [DllImport("user32.dll")]
    public static extern bool ShowWindowAsync(nint hwnd, int command);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(nint hwnd, out Rect rect);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);

    [DllImport("user32.dll")]
    static extern nint GetWindow(nint hwnd, uint command);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(nint hwnd);

    [DllImport("user32.dll")]
    public static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(nint hwnd);

    [DllImport("user32.dll")]
    static extern nint MonitorFromWindow(nint hwnd, uint flags);

    [DllImport("user32.dll")]
    static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    static extern nint GetWindowLongPtr(nint hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);

    //no focus on click, hidden from alt tab
    public static void MakeToolWindow(nint hwnd)
    {
        const int exStyle = -20;
        SetWindowLongPtr(hwnd, exStyle, GetWindowLongPtr(hwnd, exStyle) | 0x08000000 | 0x80);
    }

    //brings the window back in front of the taskbar
    public static void KeepAbove(nint hwnd, nint taskbar)
    {
        nint above = GetWindow(hwnd, 3);
        while (above != 0 && above != taskbar)
            above = GetWindow(above, 3);

        //topmost, no move, no resize, taskbar stays where it is
        if (above == taskbar)
            SetWindowPos(hwnd, -1, 0, 0, 0, 0, NoActivate | 0x1 | 0x2 | 0x200);
    }

    //fullscreen app on the taskbar's monitor
    public static bool IsFullscreenOver(nint taskbar)
    {
        nint fg = GetForegroundWindow();
        if (fg == 0) return false;

        StringBuilder cls = new(64);
        GetClassName(fg, cls, cls.Capacity);
        if (cls.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Windows.UI.Core.CoreWindow") return false;

        nint monitor = MonitorFromWindow(taskbar, 2);
        if (MonitorFromWindow(fg, 2) != monitor) return false;

        MonitorInfo info = new() { Size = Marshal.SizeOf<MonitorInfo>() };
        GetMonitorInfo(monitor, ref info);
        GetWindowRect(fg, out Rect r);
        Rect m = info.Monitor;
        return r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom;
    }
}
