using System.Text.Json;
using Microsoft.Maui.Controls.Shapes;
using Collection = STREAM.MusicCatalog.Collection;
using Track = STREAM.MusicCatalog.Track;

namespace STREAM.Mobile;

/// <summary>Music: a home screen of recommendations, search (songs, playlists, albums), and the user's own library.</summary>
public sealed class MusicPage : ContentPage
{
    private readonly Button homeChip = Theme.Chip("Home", true), searchChip = Theme.Chip("Search"), libraryChip = Theme.Chip("Library");
    private readonly ContentView body = new();
    private readonly VerticalStackLayout home = new() { Spacing = 4, Padding = new Thickness(0, 0, 0, 16) };
    private readonly VerticalStackLayout library = new() { Spacing = 2, Padding = new Thickness(0, 8) };
    private readonly VerticalStackLayout results = new() { Spacing = 2, Padding = new Thickness(0, 0, 0, 16) };
    private readonly SearchBar search = new() { Placeholder = "Songs, artists, albums, playlists" };
    private readonly Button songsTab = Theme.Chip("Songs", true), playlistsTab = Theme.Chip("Playlists"), albumsTab = Theme.Chip("Albums");
    private readonly View homeView, searchView, libraryView;
    private MusicCatalog.SearchResults? found;
    private string resultKind = "Songs";
    private bool homeLoaded;

    public MusicPage()
    {
        Title = "Music";
        homeView = new ScrollView { Content = home };
        libraryView = new ScrollView { Content = library };
        search.SearchButtonPressed += async (_, _) => await SearchAsync();
        foreach (var (tab, kind) in new[] { (songsTab, "Songs"), (playlistsTab, "Playlists"), (albumsTab, "Albums") })
            tab.Clicked += (_, _) => { resultKind = kind; ShowResults(); };
        var searchPage = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star) } };
        searchPage.Add(search, 0, 0);
        searchPage.Add(new HorizontalStackLayout { Spacing = 8, Padding = new Thickness(12, 4), Children = { songsTab, playlistsTab, albumsTab } }, 0, 1);
        searchPage.Add(new ScrollView { Content = results }, 0, 2);
        searchView = searchPage;

        homeChip.Clicked += (_, _) => Show(homeChip);
        searchChip.Clicked += (_, _) => Show(searchChip);
        libraryChip.Clicked += (_, _) => Show(libraryChip);
        var chips = new HorizontalStackLayout { Spacing = 8, Padding = new Thickness(12, 8), Children = { homeChip, searchChip, libraryChip } };
        var page = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
        page.Add(chips, 0, 0); page.Add(body, 0, 1); page.Add(new NowPlayingBar(), 0, 2);
        Content = page;
        body.Content = homeView;
        MusicLibrary.Changed += () => { if (body.Content == libraryView) BuildLibrary(); };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!homeLoaded) await LoadHomeAsync();
        if (body.Content == libraryView) BuildLibrary();
    }

    private void Show(Button chip)
    {
        foreach (var c in new[] { homeChip, searchChip, libraryChip }) Theme.Style(c, c == chip);
        body.Content = chip == homeChip ? homeView : chip == searchChip ? searchView : libraryView;
        if (chip == libraryChip) BuildLibrary();
        if (chip == searchChip) search.Focus();
    }

    private async Task LoadHomeAsync()
    {
        home.Children.Clear();
        home.Add(new ActivityIndicator { IsRunning = true, Color = Theme.Accent, Margin = 40 });
        try
        {
            var sections = await MusicCatalog.HomeAsync(MusicPlayer.Http);
            home.Children.Clear();
            foreach (var s in sections) home.Add(MusicViews.Shelf(s, Navigation));
            homeLoaded = sections.Count > 0;
            if (!homeLoaded) home.Add(Theme.Small("Nothing to recommend right now."));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            home.Children.Clear();
            var retry = Theme.Chip("Try again");
            retry.Clicked += async (_, _) => await LoadHomeAsync();
            home.Add(new VerticalStackLayout { Padding = 24, Spacing = 12, Children = { new Label { Text = "Music couldn't be reached. Check the connection.", TextColor = Theme.Muted }, retry } });
        }
    }

    private async Task SearchAsync()
    {
        string text = search.Text?.Trim() ?? "";
        if (text.Length == 0) return;
        results.Children.Clear();
        results.Add(new ActivityIndicator { IsRunning = true, Color = Theme.Accent, Margin = 40 });
        try { found = await MusicCatalog.SearchAsync(MusicPlayer.Http, text); ShowResults(); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            results.Children.Clear();
            results.Add(new Label { Text = "Search isn't available right now. Check the connection.", TextColor = Theme.Muted, Margin = 24 });
        }
    }

    private void ShowResults()
    {
        foreach (var (tab, kind) in new[] { (songsTab, "Songs"), (playlistsTab, "Playlists"), (albumsTab, "Albums") }) Theme.Style(tab, kind == resultKind);
        results.Children.Clear();
        if (found == null) return;
        if (resultKind == "Songs")
        {
            for (int i = 0; i < found.items.Count; i++) results.Add(MusicViews.TrackRow(found.items, i, Navigation));
            if (found.items.Count == 0) results.Add(new Label { Text = "No songs found.", TextColor = Theme.Muted, Margin = 24 });
        }
        else
        {
            var list = resultKind == "Playlists" ? found.playlists : found.albums;
            foreach (var c in list) results.Add(MusicViews.CollectionRow(c, Navigation));
            if (list.Count == 0) results.Add(new Label { Text = "None found.", TextColor = Theme.Muted, Margin = 24 });
        }
    }

    private void BuildLibrary()
    {
        var lib = MusicLibrary.Current;
        library.Children.Clear();
        library.Add(MusicViews.LibraryRow("★", "Favorites", $"{lib.Favorites.Count} songs", () => Navigation.PushAsync(TracksPage.Favorites())));
        library.Add(MusicViews.LibraryRow("◷", "Recently played", $"{lib.Recent.Count} songs", () => Navigation.PushAsync(TracksPage.Recent())));
        if (MusicPlayer.Queue.Count > 0) library.Add(MusicViews.LibraryRow("≡", "Queue", $"{MusicPlayer.Queue.Count - Math.Max(0, MusicPlayer.Index)} songs", () => Navigation.PushAsync(TracksPage.Queue())));
        var heading = Theme.Title("Your playlists", 17); heading.Margin = new Thickness(16, 18, 16, 6);
        library.Add(heading);
        foreach (var p in lib.Playlists) library.Add(MusicViews.LibraryRow("♪", p.Name, $"{p.Tracks.Count} songs", () => Navigation.PushAsync(TracksPage.ForPlaylist(p))));
        library.Add(MusicViews.LibraryRow("+", "New playlist", "", async () =>
        {
            string? name = await DisplayPromptAsync("New playlist", "Name", "Create", "Cancel", "My playlist", 60);
            if (!string.IsNullOrWhiteSpace(name)) lib.NewPlaylist(name.Trim());
        }));
        var autoplay = new Switch { IsToggled = lib.Autoplay, OnColor = Theme.Accent, VerticalOptions = LayoutOptions.Center };
        autoplay.Toggled += (_, e) => { lib.Autoplay = e.Value; lib.Save(); };
        var row = new Grid { Padding = new Thickness(16, 18), ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        row.Add(new VerticalStackLayout { Children = { new Label { Text = "Keep playing similar songs", FontSize = 15 }, Theme.Small("When the queue ends") } }, 0);
        row.Add(autoplay, 1);
        library.Add(row);
    }
}

/// <summary>Rows, cards and shelves shared by the music pages.</summary>
internal static class MusicViews
{
    private static Page? Top => Shell.Current?.CurrentPage;

    private static Border Thumb(string url, double size, double radius = 6) => new()
    {
        StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = radius }, BackgroundColor = Theme.Raised, WidthRequest = size, HeightRequest = size,
        Content = new Image { Source = Theme.Image(url), Aspect = Aspect.AspectFill },
    };

    private static void OnTap(View view, Func<Task> action)
    {
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await action();
        view.GestureRecognizers.Add(tap);
    }

    /// <summary>A song: tap to play it (and the rest of <paramref name="list"/> after it); ☆ and ⋮ for more.</summary>
    public static View TrackRow(IReadOnlyList<Track> list, int index, INavigation nav, MusicPlaylist? inPlaylist = null, Action? changed = null)
    {
        var t = list[index];
        var lib = MusicLibrary.Current;
        var star = new Label { Text = lib.IsFavorite(t) ? "★" : "☆", FontSize = 20, TextColor = Theme.Accent, VerticalOptions = LayoutOptions.Center, Padding = new Thickness(10, 8) };
        OnTap(star, () => { star.Text = lib.ToggleFavorite(t) ? "★" : "☆"; return Task.CompletedTask; });
        var more = new ImageButton { Source = "more.png", WidthRequest = 36, HeightRequest = 40, Padding = 8, BackgroundColor = Colors.Transparent };
        more.Clicked += async (_, _) => await MoreAsync(t, inPlaylist, changed);
        bool playing = MusicPlayer.IsActive && MusicPlayer.Current?.id == t.id;
        var title = new Label { Text = t.title, FontSize = 15, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation, TextColor = playing ? Theme.Accent : Theme.Text };
        var by = Theme.Small(string.Join(" · ", new[] { t.artist, t.duration }.Where(s => !string.IsNullOrEmpty(s))));
        var row = new Grid { Padding = new Thickness(12, 6, 0, 6), ColumnSpacing = 12, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto) } };
        row.Add(Thumb(t.thumb, 48), 0);
        row.Add(new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { title, by } }, 1);
        row.Add(star, 2); row.Add(more, 3);
        OnTap(row, () => MusicPlayer.PlayAsync(list, index));
        return row;
    }

    private static async Task MoreAsync(Track t, MusicPlaylist? inPlaylist, Action? changed)
    {
        var page = Top; if (page == null) return;
        var lib = MusicLibrary.Current;
        var options = new List<string> { "Play next", "Add to queue", "Add to playlist…" };
        if (inPlaylist != null) options.Add("Remove from this playlist");
        string? pick = await page.DisplayActionSheetAsync(t.title, "Cancel", null, options.ToArray());
        switch (pick)
        {
            case "Play next": MusicPlayer.PlayNext(t); App.Toast("Plays next."); break;
            case "Add to queue": MusicPlayer.AddToQueue(t); App.Toast("Added to the queue."); break;
            case "Remove from this playlist": inPlaylist!.Tracks.RemoveAll(x => x.id == t.id); lib.Save(); changed?.Invoke(); break;
            case "Add to playlist…":
                var names = lib.Playlists.Select(p => p.Name).Append("New playlist…").ToArray();
                string? target = await page.DisplayActionSheetAsync("Add to playlist", "Cancel", null, names);
                if (target == "New playlist…")
                {
                    string? name = await page.DisplayPromptAsync("New playlist", "Name", "Create", "Cancel", "My playlist", 60);
                    if (!string.IsNullOrWhiteSpace(name)) { lib.NewPlaylist(name.Trim(), new[] { t }); App.Toast("Added to " + name.Trim() + "."); }
                }
                else if (lib.Playlists.FirstOrDefault(p => p.Name == target) is { } list) { lib.AddTo(list, t); App.Toast("Added to " + list.Name + "."); }
                break;
        }
    }

    /// <summary>A playlist or album in a list (search results).</summary>
    public static View CollectionRow(Collection c, INavigation nav)
    {
        var row = new Grid { Padding = new Thickness(12, 6), ColumnSpacing = 12, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
        row.Add(Thumb(c.thumb, 56), 0);
        row.Add(new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { new Label { Text = c.title, FontSize = 15, MaxLines = 2, LineBreakMode = LineBreakMode.TailTruncation }, Theme.Small(c.subtitle) } }, 1);
        OnTap(row, () => nav.PushAsync(TracksPage.ForCollection(c)));
        return row;
    }

    /// <summary>A playlist or album as a card on a shelf.</summary>
    public static View CollectionCard(Collection c, INavigation nav)
    {
        var title = new Label { Text = c.title, FontSize = 13, MaxLines = 2, LineBreakMode = LineBreakMode.TailTruncation };
        var card = new VerticalStackLayout { WidthRequest = 140, Spacing = 4, Children = { Thumb(c.thumb, 140, 10), title, Theme.Small(c.subtitle) } };
        OnTap(card, () => nav.PushAsync(TracksPage.ForCollection(c)));
        return card;
    }

    /// <summary>A home-screen section: a few songs, or a row of playlists and albums to scroll across.</summary>
    public static View Shelf(MusicCatalog.Section s, INavigation nav)
    {
        var stack = new VerticalStackLayout { Spacing = 2 };
        var heading = Theme.Title(s.title, 18); heading.Margin = new Thickness(16, 18, 16, 6);
        stack.Add(heading);
        var songs = s.songs.Take(6).ToList();
        for (int i = 0; i < songs.Count; i++) stack.Add(TrackRow(songs, i, nav));
        if (s.collections.Count > 0)
        {
            var strip = new HorizontalStackLayout { Spacing = 12, Padding = new Thickness(16, 0) };
            foreach (var c in s.collections) strip.Add(CollectionCard(c, nav));
            stack.Add(new ScrollView { Orientation = ScrollOrientation.Horizontal, HorizontalScrollBarVisibility = ScrollBarVisibility.Never, Content = strip });
        }
        return stack;
    }

    public static View LibraryRow(string glyph, string title, string subtitle, Func<Task> open)
    {
        var icon = new Label { Text = glyph, FontSize = 22, TextColor = Theme.Accent, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center };
        var row = new Grid { Padding = new Thickness(12, 6), ColumnSpacing = 12, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
        row.Add(new Border { StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 8 }, BackgroundColor = Theme.Raised, WidthRequest = 52, HeightRequest = 52, Content = icon }, 0);
        var text = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { new Label { Text = title, FontSize = 15 } } };
        if (subtitle.Length > 0) text.Add(Theme.Small(subtitle));
        row.Add(text, 1);
        OnTap(row, open);
        return row;
    }
}
