namespace STREAM.Mobile;

/// <summary>
/// The strip above the tabs while radio or music plays (video has its own page): artwork, title, play/pause,
/// previous/next for music, and a close button that stops playback.
/// </summary>
public sealed class NowPlayingBar : ContentView
{
    private readonly Image art = new() { WidthRequest = 44, HeightRequest = 44, Aspect = Aspect.AspectFill, BackgroundColor = Theme.Raised };
    private readonly Label title = new() { FontSize = 14, FontAttributes = FontAttributes.Bold, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation };
    private readonly Label subtitle = Theme.Small();
    private readonly ImageButton prev = Button("prev.png"), toggle = Button("play.png"), next = Button("next.png"), close = Button("close.png");
    private readonly ProgressBar progress = new() { ProgressColor = Theme.Accent, HeightRequest = 2, BackgroundColor = Theme.Raised };
    private IDispatcherTimer? timer;

    public NowPlayingBar()
    {
        IsVisible = false;
        BackgroundColor = Theme.Surface;
        prev.Clicked += async (_, _) => await MusicPlayer.PreviousAsync();
        next.Clicked += async (_, _) => await MusicPlayer.NextAsync();
        toggle.Clicked += (_, _) => Playback.TogglePause();
        close.Clicked += (_, _) => Playback.Stop();
        var text = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { title, subtitle } };
        var row = new Grid
        {
            Padding = new Thickness(10, 6, 4, 6), ColumnSpacing = 8,
            ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto) },
        };
        row.Add(new Border { StrokeThickness = 0, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 6 }, Content = art }, 0);
        row.Add(text, 1); row.Add(prev, 2); row.Add(toggle, 3); row.Add(next, 4); row.Add(close, 5);
        Content = new VerticalStackLayout { Children = { progress, row } };
        Loaded += (_, _) => { Playback.Changed += Update; Update(); };
        Unloaded += (_, _) => { Playback.Changed -= Update; timer?.Stop(); };
    }

    private static ImageButton Button(string icon) => new() { Source = icon, WidthRequest = 40, HeightRequest = 40, Padding = 8, BackgroundColor = Colors.Transparent, CornerRadius = 20 };

    private void Update()
    {
        var now = Playback.Current;
        IsVisible = now != null && !now.IsVideo;
        if (!IsVisible) { timer?.Stop(); return; }
        title.Text = now!.Title;
        subtitle.Text = Playback.IsLoading ? "Loading…" : now.Subtitle;
        art.Source = Theme.Image(now.Artwork);
        toggle.Source = Playback.IsPaused ? "play.png" : "pause.png";
        prev.IsVisible = next.IsVisible = MusicPlayer.IsActive;
        timer ??= CreateTimer();
        if (!timer.IsRunning) timer.Start();
        Tick();
    }

    private IDispatcherTimer CreateTimer()
    {
        var t = Dispatcher.CreateTimer();
        t.Interval = TimeSpan.FromSeconds(1);
        t.Tick += (_, _) => Tick();
        return t;
    }

    private void Tick()
    {
        var length = Playback.Duration;
        progress.IsVisible = length > TimeSpan.Zero;
        if (progress.IsVisible) progress.Progress = Math.Clamp(Playback.Position / length, 0, 1);
    }
}
