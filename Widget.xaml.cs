using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace SpotifyTaskbar;

public partial class Widget : Window
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "SpotifyTaskbar";
    const double OpenHeight = 178;

    public nint Handle;
    Taskbar taskbar = new();
    SpotifyMedia media = new();
    SpotifyVolume mixer = new();
    DispatcherTimer layoutTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    DispatcherTimer hoverTimer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    float volume = 1;
    bool muted;
    bool hasVolume;
    bool menuOpen;
    bool slidersOpen;
    double seekTo;
    bool autoStart;

    public Widget()
    {
        InitializeComponent();

        WindowInteropHelper helper = new(this) { Owner = taskbar.Handle };
        Handle = helper.EnsureHandle();
        Native.MakeToolWindow(Handle);

        media.Changed += ShowTrack;
        media.Start();

        layoutTimer.Tick += (_, _) => UpdateLayoutOnTaskbar();
        layoutTimer.Start();
        hoverTimer.Tick += (_, _) => CheckLeave();
        ShowVolume();
        ShowTrack();
    }

    public new void Show() => UpdateLayoutOnTaskbar();

    public void Dispose()
    {
        layoutTimer.Stop();
        hoverTimer.Stop();
        media.Changed -= ShowTrack;
        media.Stop();
        taskbar.Release();
    }

    void UpdateLayoutOnTaskbar()
    {
        if (!Native.IsWindow(Handle)) return;

        double scale = taskbar.Scale;
        Native.Rect bar = taskbar.Bounds;
        int w = (int)Math.Round(236 * scale);
        int h = (int)Math.Round(200 * scale);
        int x = taskbar.TrayLeft - w - (int)Math.Round(4 * scale);
        int y = bar.Bottom - h;

        Body.Height = bar.Height / scale;
        Volume.Margin = new Thickness(0, 0, 4, (Body.Height - 32) / 2);
        Seek.Margin = new Thickness(0, 0, 0, Body.Height - 2);
        Menu.Margin = new Thickness(0, 0, 0, Body.Height - 2);

        //task buttons can use the space the content leaves free
        taskbar.Reserve(x + w - (int)Math.Ceiling(Body.ActualWidth * scale));
        Native.GetWindowRect(Handle, out Native.Rect r);
        if (r.Left != x || r.Top != y || r.Width != w || r.Height != h)
            Native.SetWindowPos(Handle, 0, x, y, w, h, Native.NoZOrder | Native.NoActivate);
        Native.KeepAbove(Handle, taskbar.Handle);

        if (Native.IsFullscreenOver(taskbar.Handle))
            Visibility = Visibility.Hidden;
        else
            Visibility = Visibility.Visible;

        if (slidersOpen)
            ShowPosition();
    }

    void ShowTrack()
    {
        TitleText.Text = media.Title;
        ArtistText.Text = media.Artist;
        PlayButton.Content = media.Playing ? "\uE769" : "\uE768";

        if (media.Cover == null)
        {
            Cover.Background = new SolidColorBrush(Color.FromArgb(0x30, 255, 255, 255));
            NoCover.Visibility = Visibility.Visible;
        }
        else
        {
            ImageBrush brush = new(media.Cover) { Stretch = Stretch.UniformToFill };
            RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
            Cover.Background = brush;
            NoCover.Visibility = Visibility.Collapsed;
        }
        VolumeCover.Background = Cover.Background;

        UpdateLayoutOnTaskbar();
    }

    //hover
    void OnEnter(object sender, MouseEventArgs e)
    {
        if (hoverTimer.IsEnabled) return;

        hoverTimer.Start();
        HideButton.Visibility = SpotifyWindow.IsOpen ? Visibility.Visible : Visibility.Collapsed;
        Controls.IsHitTestVisible = true;
        Fade(Highlight, 1);
        Fade(Controls, 1);
        Fade(Volume, 1);
        Fade(Info, 0);
        OpenSliders();
        ReadVolume();
    }

    void CheckLeave()
    {
        if (Track.IsMouseCaptured) return;
        if (SeekTrack.IsMouseCaptured) return;
        if (!Native.GetCursorPos(out Native.Point p)) return;

        if (!IsNear(p))
            Leave();
    }

    //square around the widget and both sliders, plus 30 pixels
    bool IsNear(Native.Point p)
    {
        double scale = taskbar.Scale;
        Native.GetWindowRect(Handle, out Native.Rect r);
        double left = r.Right - Body.ActualWidth * scale;
        double top = r.Bottom - (Volume.Margin.Bottom + OpenHeight) * scale;
        return p.X >= left - 30 && p.X <= r.Right + 30 && p.Y >= top - 30 && p.Y <= r.Bottom + 30;
    }

    void Leave()
    {
        hoverTimer.Stop();
        Controls.IsHitTestVisible = false;
        CloseSliders();
        CloseMenu();
        Fade(Highlight, 0);
        Fade(Controls, 0);
        Fade(Volume, 0);
        Fade(Info, 1);
    }

    static void Fade(UIElement element, double to) => Animate(element, OpacityProperty, to, 150);

    static void Animate(UIElement element, DependencyProperty property, double to, int ms)
    {
        DoubleAnimation animation = new(to, TimeSpan.FromMilliseconds(ms))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        element.BeginAnimation(property, animation);
    }

    //buttons
    void OnPrevious(object sender, RoutedEventArgs e) => media.Previous();
    void OnPlayPause(object sender, RoutedEventArgs e) => media.PlayPause();
    void OnNext(object sender, RoutedEventArgs e) => media.Next();

    void OnHide(object sender, RoutedEventArgs e)
    {
        SpotifyWindow.Hide();
        HideButton.Visibility = Visibility.Collapsed;
    }

    //sliders
    void OpenSliders()
    {
        slidersOpen = true;
        Animate(Volume, HeightProperty, OpenHeight, 200);
        Fade(Slider, 1);
        if (media.Length == TimeSpan.Zero) return;

        ShowPosition();
        Animate(Seek, HeightProperty, 44, 200);
        Fade(Seek, 1);
    }

    void CloseSliders()
    {
        slidersOpen = false;
        Animate(Volume, HeightProperty, 32, 160);
        Fade(Slider, 0);
        Animate(Seek, HeightProperty, 0, 160);
        Fade(Seek, 0);
    }

    //song position
    void ShowPosition()
    {
        double at = 0;
        if (media.Length > TimeSpan.Zero) at = media.Position / media.Length;
        if (SeekTrack.IsMouseCaptured) at = seekTo;

        double range = Math.Max(0, SeekTrack.ActualWidth - SeekThumb.Width);
        SeekFill.Width = at * range + SeekThumb.Width / 2;
        SeekThumb.Margin = new Thickness(at * range, 0, 0, 0);
        PositionText.Text = Time(at * media.Length);
        LengthText.Text = Time(media.Length);
    }

    static string Time(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

    void OnSeekDown(object sender, MouseButtonEventArgs e)
    {
        SeekTrack.CaptureMouse();
        DragSeek(e);
    }

    void OnSeekMove(object sender, MouseEventArgs e)
    {
        if (SeekTrack.IsMouseCaptured)
            DragSeek(e);
    }

    //skips when let go
    void OnSeekUp(object sender, MouseButtonEventArgs e)
    {
        if (!SeekTrack.IsMouseCaptured) return;

        media.Seek(seekTo * media.Length);
        SeekTrack.ReleaseMouseCapture();
    }

    void DragSeek(MouseEventArgs e)
    {
        double half = SeekThumb.Width / 2;
        double x = e.GetPosition(SeekTrack).X;
        seekTo = Math.Clamp((x - half) / (SeekTrack.ActualWidth - SeekThumb.Width), 0, 1);
        ShowPosition();
    }

    //volume
    async void ReadVolume()
    {
        var result = await mixer.Read();
        hasVolume = result != null;
        if (result != null && !Track.IsMouseCaptured)
        {
            volume = result.Value.volume;
            muted = result.Value.muted;
        }
        ShowVolume();
    }

    void ChangeVolume(double value)
    {
        if (!hasVolume) return;

        volume = (float)Math.Clamp(value, 0, 1);
        mixer.SetVolume(volume);
        if (muted)
        {
            muted = false;
            mixer.SetMuted(false);
        }
        ShowVolume();
    }

    void ShowVolume()
    {
        double shown = muted ? 0 : volume;
        double range = Track.Height - Thumb.Height;
        Fill.Height = shown * range + Thumb.Height / 2;
        Thumb.Margin = new Thickness(0, 0, 0, shown * range);
        VolumeText.Text = hasVolume ? Math.Round(shown * 100).ToString() : "-";

        string icon = "\uE995";
        if (shown < 0.66) icon = "\uE994";
        if (shown < 0.33) icon = "\uE993";
        if (shown == 0) icon = "\uE74F";
        MuteButton.Content = icon;
    }

    void OnMute(object sender, RoutedEventArgs e)
    {
        if (!hasVolume) return;

        muted = !muted;
        mixer.SetMuted(muted);
        ShowVolume();
    }

    void OnVolumeWheel(object sender, MouseWheelEventArgs e) => ChangeVolume(volume + e.Delta / 120.0 * 0.05);

    void OnTrackDown(object sender, MouseButtonEventArgs e)
    {
        Track.CaptureMouse();
        DragVolume(e);
    }

    void OnTrackMove(object sender, MouseEventArgs e)
    {
        if (Track.IsMouseCaptured)
            DragVolume(e);
    }

    void OnTrackUp(object sender, MouseButtonEventArgs e) => Track.ReleaseMouseCapture();

    void DragVolume(MouseEventArgs e)
    {
        double half = Thumb.Height / 2;
        double y = e.GetPosition(Track).Y;
        ChangeVolume(1 - (y - half) / (Track.Height - Thumb.Height));
    }

    //right click menu
    void OnRightClick(object sender, MouseButtonEventArgs e)
    {
        if (menuOpen)
        {
            CloseMenu();
            OpenSliders();
            return;
        }

        menuOpen = true;
        CloseSliders();
        ShowAutoStart();
        Menu.IsHitTestVisible = true;
        Animate(Menu, HeightProperty, 104, 200);
        Fade(Menu, 1);
    }

    void CloseMenu()
    {
        menuOpen = false;
        Menu.IsHitTestVisible = false;
        Animate(Menu, HeightProperty, 0, 160);
        Fade(Menu, 0);
    }

    void OnOpen(object sender, RoutedEventArgs e)
    {
        SpotifyWindow.Open();
        CloseMenu();
        OpenSliders();
    }

    void ShowAutoStart()
    {
        using RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey);
        autoStart = key?.GetValue(RunName) != null;
        AutoStart.Tag = autoStart ? "\uE73E" : "";
    }

    void OnAutoStart(object sender, RoutedEventArgs e)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (autoStart)
            key.DeleteValue(RunName, false);
        else
            key.SetValue(RunName, $"\"{Environment.ProcessPath}\"");
        ShowAutoStart();
    }

    void OnExit(object sender, RoutedEventArgs e) => Application.Current.Shutdown();
}
