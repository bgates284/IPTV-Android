using AndroidX.Core.View;

namespace STREAM.Mobile;

/// <summary>Full-screen video for a channel, film or episode. Back (or leaving the page) stops it.</summary>
public sealed class PlayerPage : ContentPage
{
    private readonly Label error = new() { TextColor = Theme.Text, HorizontalTextAlignment = TextAlignment.Center, VerticalOptions = LayoutOptions.Center, Margin = 32, IsVisible = false };
    private readonly Label title;

    public PlayerPage(ChannelItem item)
    {
        Title = item.CardTitle;
        BackgroundColor = Colors.Black;
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetTabBarIsVisible(this, false);
        title = new Label { Text = item.CardTitle, FontSize = 16, FontAttributes = FontAttributes.Bold, Margin = new Thickness(20, 16), VerticalOptions = LayoutOptions.Start, Shadow = new Shadow { Brush = Brush.Black, Radius = 6, Opacity = 1 } };
        Content = new Grid { new VideoView(), title, error };
        string subtitle = item.Kind == "Live TV" ? item.Group : item.CardSubtitle;
        Playback.Play(item.Url, new NowPlaying(item.CardTitle, subtitle, item.ArtworkUrl, item.Kind, true));
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Playback.Failed += OnFailed;
        Playback.Changed += OnChanged;
        SetImmersive(true);
        // The title shows for a few seconds; the player's own controls appear on a tap.
        Dispatcher.DispatchDelayed(TimeSpan.FromSeconds(4), () => title.FadeToAsync(0, 600));
    }

    protected override void OnDisappearing()
    {
        Playback.Failed -= OnFailed;
        Playback.Changed -= OnChanged;
        SetImmersive(false);
        base.OnDisappearing();
    }

    protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
    {
        base.OnNavigatedFrom(args);
        if (Playback.Current?.IsVideo == true) Playback.Stop();
    }

    private void OnChanged() { if (Playback.IsPlaying) error.IsVisible = false; }
    private void OnFailed(string why)
    {
        error.Text = "This stream couldn't be played.\n" + why + "\n\nIt may be offline, or in a format the phone can't decode.";
        error.IsVisible = true;
    }

    private static void SetImmersive(bool on)
    {
        if (Platform.CurrentActivity?.Window is not { } window) return;
        var controller = WindowCompat.GetInsetsController(window, window.DecorView!)!;
        if (on)
        {
            controller.SystemBarsBehavior = WindowInsetsControllerCompat.BehaviorShowTransientBarsBySwipe;
            controller.Hide(WindowInsetsCompat.Type.SystemBars());
        }
        else controller.Show(WindowInsetsCompat.Type.SystemBars());
    }
}
