using AndroidX.Media3.UI;
using Microsoft.Maui.Handlers;

namespace STREAM.Mobile;

/// <summary>Shows <see cref="Playback"/>'s video, with Media3's own controls (play/pause, seek, buffering).</summary>
public sealed class VideoView : View { }

public sealed class VideoViewHandler : ViewHandler<VideoView, PlayerView>
{
    public VideoViewHandler() : base(ViewMapper) { }

    protected override PlayerView CreatePlatformView() => new(Context)
    {
        Player = Playback.Exo,
        UseController = true,
        KeepScreenOn = true,
        ControllerShowTimeoutMs = 3000,
    };

    protected override void ConnectHandler(PlayerView platformView)
    {
        base.ConnectHandler(platformView);
        platformView.SetShowBuffering(PlayerView.ShowBufferingWhenPlaying);
        platformView.SetBackgroundColor(Android.Graphics.Color.Black);
    }

    protected override void DisconnectHandler(PlayerView platformView)
    {
        platformView.Player = null;
        base.DisconnectHandler(platformView);
    }
}
