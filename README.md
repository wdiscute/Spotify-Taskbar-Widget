# Spotify Taskbar Widget

A small Spotify widget for the Windows 10 taskbar. It sits next to the tray icons and shows the album cover, song and artist.

![The widget on the taskbar](widget.webp)

- Hover it for previous, play/pause and next, plus volume and song position sliders.
- The X hides Spotify's window while the music keeps playing.
- Right click it to open Spotify, start the widget with Windows or exit.

## Download

Get `SpotifyTaskbar.exe` from the [releases page](https://github.com/wdiscute/Spotify-Taskbar-Widget/releases) and run it. There is nothing to install.

Windows may warn about an unknown publisher the first time, because the exe isn't signed.

## Build

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
dotnet build -c Release
```

## License

[MIT](LICENSE). Not affiliated with Spotify.
