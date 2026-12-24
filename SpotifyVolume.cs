using System.Diagnostics;
using NAudio.CoreAudioApi;

namespace SpotifyTaskbar;

//spotify's own slider in the windows volume mixer
class SpotifyVolume
{
    readonly object gate = new();
    readonly List<MMDevice> devices = [];
    readonly List<AudioSessionControl> sessions = [];
    volatile float target;

    //null when spotify has no audio session yet
    public Task<(float volume, bool muted)?> Read() => Task.Run<(float, bool)?>(() =>
    {
        lock (gate)
        {
            try
            {
                FindSessions();
                if (sessions.Count == 0) return null;
                SimpleAudioVolume v = sessions[0].SimpleAudioVolume;
                return (v.Volume, v.Mute);
            }
            catch (Exception)
            {
                return null;
            }
        }
    });

    public void SetVolume(float volume)
    {
        target = volume;
        Apply(o => o.Volume = target);
    }

    public void SetMuted(bool muted) => Apply(o => o.Mute = muted);

    void Apply(Action<SimpleAudioVolume> change) => Task.Run(() =>
    {
        lock (gate)
        {
            foreach (AudioSessionControl s in sessions)
            {
                try
                {
                    change(s.SimpleAudioVolume);
                }
                catch (Exception)
                {
                    //session ended, the next read finds the new one
                }
            }
        }
    });

    void FindSessions()
    {
        foreach (AudioSessionControl s in sessions)
            s.Dispose();
        foreach (MMDevice d in devices)
            d.Dispose();
        sessions.Clear();
        devices.Clear();

        HashSet<uint> pids = [];
        foreach (Process p in Process.GetProcessesByName("Spotify"))
        {
            pids.Add((uint)p.Id);
            p.Dispose();
        }

        using MMDeviceEnumerator enumerator = new();
        foreach (MMDevice d in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            devices.Add(d);
            SessionCollection all = d.AudioSessionManager.Sessions;
            for (int i = 0; i < all.Count; i++)
            {
                AudioSessionControl s = all[i];
                if (pids.Contains(s.GetProcessID))
                    sessions.Add(s);
                else
                    s.Dispose();
            }
        }
    }
}
