using Microsoft.Maui.Controls.Shapes;

namespace STREAM.Mobile;

/// <summary>Internet radio from Radio Browser: the most-played stations, search by name or genre, and favorites.</summary>
public sealed class RadioPage : ContentPage
{
    private static readonly ArtworkConverter Artwork = new();
    private readonly RadioDirectory radio = new(System.IO.Path.Combine(FileSystem.AppDataDirectory, "radio"));
    private readonly List<ChannelItem> favorites;
    private readonly SearchBar search = new() { Placeholder = "Search stations or genres (jazz, bbc…)" };
    private readonly Button popular = Theme.Chip("Popular", true), favoritesChip = Theme.Chip("★ Favorites");
    private readonly CollectionView list;
    private readonly Label status = new() { TextColor = Theme.Muted, HorizontalTextAlignment = TextAlignment.Center, Margin = 24, VerticalOptions = LayoutOptions.Center };
    private readonly ActivityIndicator spinner = new() { Color = Theme.Accent, VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Center };
    private List<ChannelItem>? popularStations;
    private bool showingFavorites;

    public RadioPage()
    {
        Title = "Radio";
        favorites = radio.LoadFavorites();
        search.SearchButtonPressed += async (_, _) => await SearchAsync();
        search.TextChanged += async (_, e) => { if (string.IsNullOrWhiteSpace(e.NewTextValue)) await ShowPopularAsync(); };
        popular.Clicked += async (_, _) => { search.Text = ""; await ShowPopularAsync(); };
        favoritesChip.Clicked += (_, _) => ShowFavorites();
        list = new CollectionView { ItemTemplate = new DataTemplate(Row) };
        var chips = new HorizontalStackLayout { Spacing = 8, Padding = new Thickness(8, 4), Children = { popular, favoritesChip } };
        var page = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
        page.Add(search, 0, 0); page.Add(chips, 0, 1); page.Add(new Grid { list, status, spinner }, 0, 2); page.Add(new NowPlayingBar(), 0, 3);
        Content = page;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (popularStations == null) await ShowPopularAsync();
    }

    private View Row()
    {
        var logo = new Image { Aspect = Aspect.AspectFit };
        logo.SetBinding(Image.SourceProperty, new Binding(nameof(ChannelItem.ArtworkUrl), converter: Artwork));
        var name = new Label { FontSize = 15, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation };
        name.SetBinding(Label.TextProperty, nameof(ChannelItem.Name));
        var details = Theme.Small();
        details.SetBinding(Label.TextProperty, nameof(ChannelItem.CardSubtitle));
        var star = new Label { FontSize = 22, TextColor = Theme.Accent, VerticalOptions = LayoutOptions.Center, Padding = new Thickness(12, 8) };
        star.SetBinding(Label.TextProperty, new Binding(nameof(ChannelItem.Favorite), converter: new StarConverter()));
        var starTap = new TapGestureRecognizer();
        starTap.Tapped += (_, _) => { if (star.BindingContext is ChannelItem s) star.Text = ToggleFavorite(s) ? "★" : "☆"; };
        star.GestureRecognizers.Add(starTap);

        var row = new Grid { Padding = new Thickness(12, 8, 4, 8), ColumnSpacing = 12, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
        row.Add(new Border { StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 8 }, BackgroundColor = Theme.Raised, WidthRequest = 48, HeightRequest = 48, Content = logo }, 0);
        row.Add(new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { name, details } }, 1);
        row.Add(star, 2);
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) =>
        {
            if (row.BindingContext is not ChannelItem s) return;
            Playback.Play(s.Url, new NowPlaying(s.Name, s.CardSubtitle, s.ArtworkUrl, "Radio", false));
            radio.CountClick(s.StationId);
        };
        row.GestureRecognizers.Add(tap);
        return row;
    }

    private bool ToggleFavorite(ChannelItem station)
    {
        bool on = favorites.All(f => f.Url != station.Url);
        station.Favorite = on;
        if (on) favorites.Insert(0, station); else favorites.RemoveAll(f => f.Url == station.Url);
        radio.SaveFavorites(favorites);
        if (showingFavorites) ShowFavorites();
        return on;
    }

    private void Show(List<ChannelItem> stations, string empty)
    {
        foreach (var s in stations) s.Favorite = favorites.Any(f => f.Url == s.Url);
        list.ItemsSource = stations;
        status.Text = empty;
        status.IsVisible = stations.Count == 0;
        spinner.IsRunning = spinner.IsVisible = false;
    }
    private void Select(Button chip)
    {
        showingFavorites = chip == favoritesChip;
        Theme.Style(popular, chip == popular); Theme.Style(favoritesChip, chip == favoritesChip);
    }

    private async Task ShowPopularAsync()
    {
        Select(popular);
        if (popularStations == null)
        {
            spinner.IsRunning = spinner.IsVisible = true; status.IsVisible = false;
            try { popularStations = await radio.Popular(CancellationToken.None); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException) { Show(new(), "The station directory couldn't be reached. Check the connection."); return; }
        }
        Show(popularStations, "No stations.");
    }

    private void ShowFavorites()
    {
        Select(favoritesChip);
        Show(favorites.ToList(), "No favorite stations yet. Tap ☆ beside a station to add it.");
    }

    private async Task SearchAsync()
    {
        string text = search.Text?.Trim() ?? "";
        if (text.Length == 0) return;
        Select(popular); Theme.Style(popular, false);
        spinner.IsRunning = spinner.IsVisible = true; status.IsVisible = false;
        try { Show(await radio.Search(text, CancellationToken.None), "No stations match “" + text + "”."); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException) { Show(new(), "The station directory couldn't be reached. Check the connection."); }
    }
}
