using Android.App;
using Android.Content;
using Android.Content.PM;
using AndroidX.Media3.Session;

namespace STREAM.Mobile;

/// <summary>
/// The media service that holds <see cref="Playback"/>'s player. Media3 runs it in the foreground while something
/// plays, with the media notification and lock-screen controls, so Android doesn't stop the sound when the screen
/// turns off or another app is opened.
/// </summary>
[Service(Exported = true, ForegroundServiceType = ForegroundService.TypeMediaPlayback)]
[IntentFilter(new[] { "androidx.media3.session.MediaSessionService" })]
public class PlaybackService : MediaSessionService
{
    private MediaSession? session;

    public override void OnCreate()
    {
        base.OnCreate();
        // Tapping the notification opens the app where it was.
        var open = new Intent(this, typeof(MainActivity)).SetFlags(ActivityFlags.SingleTop);
        var pending = PendingIntent.GetActivity(this, 0, open, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
        session = new MediaSession.Builder(this, Playback.Exo).SetSessionActivity(pending)!.Build()!;
        AddSession(session);
    }

    public override MediaSession? OnGetSession(MediaSession.ControllerInfo? controllerInfo) => session;

    // Swiping the app away keeps the music going; with nothing playing the service ends with it.
    public override void OnTaskRemoved(Intent? rootIntent)
    {
        if (!Playback.Exo.PlayWhenReady || Playback.Exo.MediaItemCount == 0) StopSelf();
    }

    public override void OnDestroy()
    {
        session?.Release();
        session = null;
        base.OnDestroy();
    }
}
