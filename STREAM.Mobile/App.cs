namespace STREAM.Mobile;

public sealed class App : Application
{
    public App()
    {
        UserAppTheme = AppTheme.Dark;
        Resources.Add(new Style(typeof(ContentPage)) { Setters = { new Setter { Property = VisualElement.BackgroundColorProperty, Value = Theme.Background } } });
        Resources.Add(new Style(typeof(Label)) { Setters = { new Setter { Property = Label.TextColorProperty, Value = Theme.Text } } });
        Resources.Add(new Style(typeof(SearchBar))
        {
            Setters =
            {
                new Setter { Property = SearchBar.TextColorProperty, Value = Theme.Text },
                new Setter { Property = SearchBar.PlaceholderColorProperty, Value = Theme.Muted },
                new Setter { Property = SearchBar.CancelButtonColorProperty, Value = Theme.Muted },
                new Setter { Property = VisualElement.BackgroundColorProperty, Value = Theme.Surface },
            }
        });
        Resources.Add(new Style(typeof(Entry))
        {
            Setters =
            {
                new Setter { Property = Entry.TextColorProperty, Value = Theme.Text },
                new Setter { Property = Entry.PlaceholderColorProperty, Value = Theme.Muted },
            }
        });
        MusicPlayer.Message += Toast;
        Playback.Failed += (why) => { if (Playback.Current?.Kind == "Radio") Toast("This station couldn't be played (" + why + ")."); };
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new AppShell());
        // Leaving the app (home, another app, or the screen turning off) pauses a film or channel; radio and music keep
        // playing. Coming back resumes it.
        bool pausedVideo = false;
        window.Stopped += (_, _) => { if (Playback.Current?.IsVideo == true && Playback.IsPlaying) { Playback.Pause(); pausedVideo = true; } };
        window.Resumed += (_, _) => { if (pausedVideo && Playback.Current?.IsVideo == true) Playback.Resume(); pausedVideo = false; };
        return window;
    }

    /// <summary>A short message at the bottom of the screen.</summary>
    public static void Toast(string text) => MainThread.BeginInvokeOnMainThread(() => Android.Widget.Toast.MakeText(Platform.AppContext, text, Android.Widget.ToastLength.Long)?.Show());
}

public sealed class AppShell : Shell
{
    public AppShell()
    {
        SetBackgroundColor(this, Theme.Surface);
        SetForegroundColor(this, Theme.Text);
        SetTitleColor(this, Theme.Text);
        SetTabBarBackgroundColor(this, Theme.Surface);
        SetTabBarForegroundColor(this, Theme.Accent);
        SetTabBarTitleColor(this, Theme.Accent);
        SetTabBarUnselectedColor(this, Theme.Muted);
        var bar = new TabBar();
        bar.Items.Add(Tab("Live TV", "tab_tv.png", () => new LibraryPage("Live TV")));
        bar.Items.Add(Tab("Movies", "tab_movies.png", () => new LibraryPage("Movies")));
        bar.Items.Add(Tab("Series", "tab_series.png", () => new LibraryPage("Series")));
        bar.Items.Add(Tab("Radio", "tab_radio.png", () => new RadioPage()));
        bar.Items.Add(Tab("Music", "tab_music.png", () => new MusicPage()));
        Items.Add(bar);
    }

    private static ShellContent Tab(string title, string icon, Func<Page> page) => new() { Title = title, Icon = icon, ContentTemplate = new DataTemplate(page) };
}
