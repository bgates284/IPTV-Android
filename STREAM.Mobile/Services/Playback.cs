using Android.Content;
using AndroidX.Media3.Common;
using AndroidX.Media3.DataSource;
using AndroidX.Media3.ExoPlayer;
using AndroidX.Media3.ExoPlayer.Source;

namespace STREAM.Mobile;

/// <summary>What is playing, for the now-playing bar and the phone's media notification.</summary>
public sealed record NowPlaying(string Title, string Subtitle, string Artwork, string Kind, bool IsVideo);

/// <summary>
/// The app's one player (Media3 ExoPlayer). It lives in <see cref="PlaybackService"/>'s media session, so sound keeps
/// going with the screen off or the app in the background, with controls on the lock screen and in the notification
/// shade. Live TV, films and episodes show it on <see cref="PlayerPage"/>; radio and music only need the sound.
/// </summary>
public static class Playback
{
    // Player.STATE_* in Media3.
    private const int StateIdle = 1, StateBuffering = 2, StateEnded = 4;
    private static IExoPlayer? exo;
    private static readonly Listener listener = new();

    public static NowPlaying? Current { get; private set; }
    /// <summary>Something started, stopped, paused or resumed.</summary>
    public static event Action? Changed;
    /// <summary>The current item played to its end.</summary>
    public static event Action? Ended;
    /// <summary>The current item couldn't be played; the text says why.</summary>
    public static event Action<string>? Failed;

    /// <summary>The player itself, created on first use (on the main thread, where its events then arrive).</summary>
    public static IExoPlayer Exo => exo ??= Create();

    private static IExoPlayer Create()
    {
        var context = Android.App.Application.Context;
        // Many IPTV servers redirect between http and https; Media3 refuses that unless told to allow it.
        var http = new DefaultHttpDataSource.Factory().SetUserAgent("STREAM/1.0")!.SetAllowCrossProtocolRedirects(true)!
            .SetConnectTimeoutMs(15000)!.SetReadTimeoutMs(20000)!;
        var sources = new DefaultMediaSourceFactory(context).SetDataSourceFactory(new DefaultDataSource.Factory(context, http))!;
        var audio = new AudioAttributes.Builder().SetUsage(C.UsageMedia)!.SetContentType(C.AudioContentTypeMusic)!.Build()!;
        var player = new ExoPlayerBuilder(context)
            .SetMediaSourceFactory(sources)!
            // Takes audio focus (pausing for calls and other apps) and pauses when headphones are unplugged.
            .SetAudioAttributes(audio, true)!
            .SetHandleAudioBecomingNoisy(true)!
            // Keeps the CPU and Wi-Fi awake while playing with the screen off.
            .SetWakeMode(C.WakeModeNetwork)!
            .Build()!;
        player.AddListener(listener);
        return player;
    }

    public static bool IsPlaying => exo?.IsPlaying == true;
    public static bool IsPaused => exo != null && Current != null && !exo.PlayWhenReady;
    public static bool IsLoading => exo != null && Current != null && exo.PlaybackState == StateBuffering;
    public static TimeSpan Position => TimeSpan.FromMilliseconds(Math.Max(0, exo?.CurrentPosition ?? 0));
    /// <summary>Zero for live streams and while the length isn't known.</summary>
    public static TimeSpan Duration => exo == null || exo.Duration < 0 || exo.IsCurrentMediaItemLive ? TimeSpan.Zero : TimeSpan.FromMilliseconds(exo.Duration);

    public static void Play(string url, NowPlaying info)
    {
        var player = Exo;
        Current = info;
        player.SetMediaItem(Item(url, info));
        player.Prepare();
        player.PlayWhenReady = true;
        StartService();
        Changed?.Invoke();
    }

    /// <summary>A playable item with its title and artwork (shown in the notification, on the lock screen and in the car).</summary>
    public static MediaItem Item(string url, NowPlaying info, string? mediaId = null, int? mediaType = null)
    {
        var meta = new MediaMetadata.Builder().SetTitle(info.Title)!.SetArtist(info.Subtitle)!.SetIsPlayable(Java.Lang.Boolean.True)!.SetIsBrowsable(Java.Lang.Boolean.False)!;
        if (mediaType is { } type) meta.SetMediaType(Java.Lang.Integer.ValueOf(type));
        if (Uri.TryCreate(info.Artwork, UriKind.Absolute, out var art) && art.Scheme is "http" or "https") meta.SetArtworkUri(Android.Net.Uri.Parse(info.Artwork));
        var item = new MediaItem.Builder().SetUri(url)!.SetMediaMetadata(meta.Build())!;
        if (mediaId != null) item.SetMediaId(mediaId);
        // HLS addresses without .m3u8 in the path aren't recognized by their extension.
        if (url.Contains(".m3u8", StringComparison.OrdinalIgnoreCase) || url.Contains("/hls/", StringComparison.OrdinalIgnoreCase)) item.SetMimeType(MimeTypes.ApplicationM3u8);
        return item.Build()!;
    }

    /// <summary>Something else (the car) is starting this on the player: show it in the app too.</summary>
    public static void Adopt(NowPlaying info)
    {
        Current = info;
        Changed?.Invoke();
    }

    public static void Pause() { if (exo != null) exo.PlayWhenReady = false; }
    public static void Resume()
    {
        if (exo == null || Current == null) return;
        if (exo.PlaybackState == StateIdle) exo.Prepare(); // after an error
        if (exo.PlaybackState == StateEnded) exo.SeekTo(0);
        exo.PlayWhenReady = true;
    }
    public static void TogglePause() { if (IsPaused) Resume(); else Pause(); }
    public static void SeekTo(TimeSpan time) => exo?.SeekTo((long)time.TotalMilliseconds);

    /// <summary>Stops and forgets the current item (the notification goes away).</summary>
    public static void Stop()
    {
        if (exo == null || Current == null) return;
        Current = null;
        exo.Stop();
        exo.ClearMediaItems();
        Changed?.Invoke();
    }

    private static void StartService()
    {
        var context = Android.App.Application.Context;
        context.StartService(new Intent(context, typeof(PlaybackService)));
    }

    private sealed class Listener : Java.Lang.Object, IPlayerListener
    {
        public void OnIsPlayingChanged(bool isPlaying) => Changed?.Invoke();
        public void OnPlayWhenReadyChanged(bool playWhenReady, int reason) => Changed?.Invoke();
        public void OnPlaybackStateChanged(int state)
        {
            Changed?.Invoke();
            if (state == StateEnded && Current != null) Ended?.Invoke();
        }
        public void OnPlayerError(PlaybackException? error)
        {
            Changed?.Invoke();
            Failed?.Invoke(error?.ErrorCodeName ?? error?.Message ?? "Unknown error");
        }
    }
}
