using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using SessionManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

namespace SpotifyTaskbar;

//track info and playback buttons, through the windows media controls
class SpotifyMedia
{
    public string Title = "Spotify";
    public string Artist = "Not playing";
    public BitmapSource Cover;
    public bool Playing;
    public TimeSpan Length;
    public event Action Changed;

    Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
    SessionManager manager;
    Session session;
    int trackRequest;
    TimeSpan lastPosition;
    DateTime lastPositionTime;

    //spotify only reports the position now and then, count on from there
    public TimeSpan Position
    {
        get
        {
            TimeSpan position = lastPosition;
            if (Playing) position += DateTime.UtcNow - lastPositionTime;
            if (position > Length) position = Length;
            if (position < TimeSpan.Zero) position = TimeSpan.Zero;
            return position;
        }
    }

    public async void Start()
    {
        manager = await SessionManager.RequestAsync();
        manager.SessionsChanged += OnSessionsChanged;
        FindSession();
    }

    public void Stop()
    {
        if (manager != null)
            manager.SessionsChanged -= OnSessionsChanged;
        SetSession(null);
    }

    void OnSessionsChanged(SessionManager m, SessionsChangedEventArgs e) => dispatcher.BeginInvoke(FindSession);
    void OnTrackChanged(Session s, MediaPropertiesChangedEventArgs e) => dispatcher.BeginInvoke(ReadTrack);
    void OnPlaybackChanged(Session s, PlaybackInfoChangedEventArgs e) => dispatcher.BeginInvoke(ReadPlayback);

    void OnTimelineChanged(Session s, TimelinePropertiesChangedEventArgs e) => dispatcher.BeginInvoke(ReadTimeline);

    void FindSession()
    {
        SetSession(manager.GetSessions().FirstOrDefault(o =>
            o.SourceAppUserModelId.Contains("spotify", StringComparison.OrdinalIgnoreCase)));
        ReadPlayback();
        ReadTimeline();
        ReadTrack();
    }

    void SetSession(Session s)
    {
        if (session != null)
        {
            session.MediaPropertiesChanged -= OnTrackChanged;
            session.PlaybackInfoChanged -= OnPlaybackChanged;
            session.TimelinePropertiesChanged -= OnTimelineChanged;
        }

        session = s;
        if (session != null)
        {
            session.MediaPropertiesChanged += OnTrackChanged;
            session.PlaybackInfoChanged += OnPlaybackChanged;
            session.TimelinePropertiesChanged += OnTimelineChanged;
        }
    }

    void SetPosition(TimeSpan position)
    {
        lastPosition = position;
        lastPositionTime = DateTime.UtcNow;
    }

    void ReadTimeline()
    {
        try
        {
            var timeline = session?.GetTimelineProperties();
            Length = timeline == null ? TimeSpan.Zero : timeline.EndTime - timeline.StartTime;
            if (timeline == null) return;

            SetPosition(timeline.Position);
            //reported a while ago
            if (timeline.LastUpdatedTime.Year > 2000)
                lastPositionTime = timeline.LastUpdatedTime.UtcDateTime;
        }
        catch (Exception)
        {
            Length = TimeSpan.Zero;
        }
    }

    void ReadPlayback()
    {
        SetPosition(Position);
        try
        {
            Playing = session?.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        }
        catch (Exception)
        {
            Playing = false;
        }
        Changed?.Invoke();
    }

    async void ReadTrack()
    {
        int request = ++trackRequest;
        Session s = session;
        if (s == null)
        {
            Title = "Spotify";
            Artist = "Not playing";
            Cover = null;
            Changed?.Invoke();
            return;
        }

        try
        {
            var props = await s.TryGetMediaPropertiesAsync();
            BitmapSource cover = null;
            if (props.Thumbnail != null)
            {
                using var stream = await props.Thumbnail.OpenReadAsync();
                using MemoryStream ms = new();
                await stream.AsStreamForRead().CopyToAsync(ms);
                cover = LoadCover(ms);
            }

            //a newer track came in while loading
            if (request != trackRequest) return;

            Title = props.Title;
            Artist = props.Artist;
            Cover = cover;
            Changed?.Invoke();
        }
        catch (Exception)
        {
            //spotify closed or changed track mid read, the next event reads again
        }
    }

    static BitmapSource LoadCover(MemoryStream ms)
    {
        if (ms.Length == 0) return null;

        ms.Position = 0;
        BitmapSource image = BitmapFrame.Create(ms, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

        //cut off the spotify branding around the cover
        if (image.PixelWidth == 300 && image.PixelHeight == 300)
            image = new CroppedBitmap(image, new Int32Rect(34, 1, 233, 233));

        image.Freeze();
        return image;
    }

    public void PlayPause() => Send(o => o.TryTogglePlayPauseAsync());
    public void Next() => Send(o => o.TrySkipNextAsync());
    public void Previous() => Send(o => o.TrySkipPreviousAsync());

    public void Seek(TimeSpan position)
    {
        SetPosition(position);
        Send(o => o.TryChangePlaybackPositionAsync(position.Ticks));
    }

    async void Send(Func<Session, Windows.Foundation.IAsyncOperation<bool>> command)
    {
        try
        {
            if (session == null)
                Process.Start(new ProcessStartInfo("spotify:") { UseShellExecute = true });
            else
                await command(session);
        }
        catch (Exception)
        {
            //spotify closed or isn't installed
        }
    }
}
