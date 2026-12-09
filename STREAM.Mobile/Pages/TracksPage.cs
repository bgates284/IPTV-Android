using System.Text.Json;
using Microsoft.Maui.Controls.Shapes;
using Collection = STREAM.MusicCatalog.Collection;
using Track = STREAM.MusicCatalog.Track;

namespace STREAM.Mobile;

/// <summary>A list of songs with Play and Shuffle: an album or playlist found online, or one of the user's own lists.</summary>
internal sealed class TracksPage : ContentPage
{
    private readonly VerticalStackLayout rows = new() { Spacing = 2, Padding = new Thickness(0, 0, 0, 16) };
    private readonly Label title, subtitle;
    private readonly Border art;
    private readonly HorizontalStackLayout actions = new() { Spacing = 8 };
    private readonly Func<Task<List<Track>>> load;
    private readonly MusicPlaylist? playlist;
    private List<Track> tracks = new();
    private bool loaded;

    private TracksPage(string name, string details, string thumb, Func<Task<List<Track>>> load, MusicPlaylist? playlist = null)
    {
        Title = name;
        this.load = load;
        this.playlist = playlist;
        title = Theme.Title(name, 22); title.MaxLines = 3;
        subtitle = Theme.Small(details); subtitle.MaxLines = 2;
        art = new Border
        {
            StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 10 }, BackgroundColor = Theme.Raised, WidthRequest = 120, HeightRequest = 120,
            Content = new Image { Source = Theme.Image(thumb), Aspect = Aspect.AspectFill },
        };
        var play = Theme.Chip("▶  Play", true);
        play.Clicked += async (_, _) => { if (tracks.Count > 0) await MusicPlayer.PlayAsync(tracks, 0); };
        var shuffle = Theme.Chip("Shuffle");
        shuffle.Clicked += async (_, _) => { if (tracks.Count > 0) await MusicPlayer.PlayAsync(tracks, Random.Shared.Next(tracks.Count), shuffle: true); };
        actions.Add(play); actions.Add(shuffle);
        var header = new Grid { Padding = 16, ColumnSpacing = 16, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
        header.Add(art, 0);
        header.Add(new VerticalStackLayout { Spacing = 6, VerticalOptions = LayoutOptions.Center, Children = { title, subtitle } }, 1);
        var top = new VerticalStackLayout { Children = { header, new ScrollView { Orientation = ScrollOrientation.Horizontal, Padding = new Thickness(16, 0, 16, 8), Content = actions } } };
        var page = new Grid { RowDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        page.Add(new ScrollView { Content = new VerticalStackLayout { Children = { top, rows } } }, 0, 0);
        page.Add(new NowPlayingBar(), 0, 1);
        Content = page;
    }

    public static TracksPage Favorites() => new("Favorites", "Songs you starred", "", () => Task.FromResult(MusicLibrary.Current.Favorites.ToList()));
    public static TracksPage Recent() => new("Recently played", "", "", () => Task.FromResult(MusicLibrary.Current.Recent.ToList()));
    public static TracksPage Queue() => new("Queue", "Playing now and next", "", () => Task.FromResult(MusicPlayer.Queue.Skip(Math.Max(0, MusicPlayer.Index)).ToList()));

    public static TracksPage ForPlaylist(MusicPlaylist list)
    {
        var page = new TracksPage(list.Name, "Your playlist", list.Tracks.FirstOrDefault()?.thumb ?? "", () => Task.FromResult(list.Tracks.ToList()), list);
        var rename = Theme.Chip("Rename");
        rename.Clicked += async (_, _) =>
        {
            string? name = await page.DisplayPromptAsync("Rename playlist", "Name", "Save", "Cancel", initialValue: list.Name, maxLength: 60);
            if (string.IsNullOrWhiteSpace(name)) return;
            list.Name = name.Trim(); MusicLibrary.Current.Save();
            page.Title = page.title.Text = list.Name;
        };
        var delete = Theme.Chip("Delete");
        delete.Clicked += async (_, _) =>
        {
            if (!await page.DisplayAlertAsync("Delete playlist", $"Delete “{list.Name}”?", "Delete", "Cancel")) return;
            MusicLibrary.Current.Playlists.Remove(list); MusicLibrary.Current.Save();
            await page.Navigation.PopAsync();
        };
        page.actions.Add(rename); page.actions.Add(delete);
        return page;
    }

    public static TracksPage ForCollection(Collection c)
    {
        TracksPage? page = null;
        page = new TracksPage(c.title, c.subtitle, c.thumb, async () =>
        {
            var detail = await MusicCatalog.CollectionAsync(MusicPlayer.Http, c.id);
            if (detail != null && detail.subtitle.Length > 0) page!.subtitle.Text = detail.subtitle;
            return detail?.tracks ?? new();
        });
        var save = Theme.Chip("Save to my playlists");
        save.Clicked += (_, _) =>
        {
            if (page.tracks.Count == 0) return;
            MusicLibrary.Current.NewPlaylist(c.title, page.tracks);
            App.Toast("Saved to your playlists.");
            save.IsEnabled = false;
        };
        page.actions.Add(save);
        return page;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        // The user's own lists may have changed while away (a song starred or added elsewhere); online ones load once.
        if (loaded && playlist == null && Title is not ("Favorites" or "Recently played" or "Queue")) return;
        rows.Children.Clear();
        if (!loaded) rows.Add(new ActivityIndicator { IsRunning = true, Color = Theme.Accent, Margin = 40 });
        try { tracks = await load(); loaded = true; }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            rows.Children.Clear();
            rows.Add(new Label { Text = "This couldn't be loaded. Check the connection.", TextColor = Theme.Muted, Margin = 24 });
            return;
        }
        Build();
    }

    private void Build()
    {
        rows.Children.Clear();
        if (playlist != null) tracks = playlist.Tracks.ToList();
        for (int i = 0; i < tracks.Count; i++) rows.Add(MusicViews.TrackRow(tracks, i, Navigation, playlist, Build));
        if (tracks.Count == 0) rows.Add(new Label { Text = "No songs here yet.", TextColor = Theme.Muted, Margin = 24 });
        if (art.Content is Image { Source: null } image && tracks.FirstOrDefault() is { } first) image.Source = Theme.Image(first.thumb);
    }
}
