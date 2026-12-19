using Microsoft.Maui.Controls.Shapes;

namespace STREAM.Mobile;

/// <summary>Live TV, Movies or Series from the playlists: search, a category filter, favorites, and a grid of cards.</summary>
public sealed class LibraryPage : ContentPage
{
    private static readonly ArtworkConverter Artwork = new();
    private readonly string kind;
    private readonly SearchBar search;
    private readonly Picker category = new() { Title = "Category", TextColor = Theme.Text, TitleColor = Theme.Muted, BackgroundColor = Theme.Surface, HorizontalOptions = LayoutOptions.Fill };
    private readonly Button favorites = Theme.Chip("★ Favorites");
    private readonly CollectionView grid;
    private readonly Label status = new() { TextColor = Theme.Muted, HorizontalTextAlignment = TextAlignment.Center, VerticalOptions = LayoutOptions.Center, Margin = 24 };
    private readonly ActivityIndicator spinner = new() { Color = Theme.Accent, VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Center };
    private bool favoritesOnly, fillingCategories;
    private int shownVersion = -1;
    private CancellationTokenSource? filtering;

    public LibraryPage(string kind)
    {
        this.kind = kind;
        Title = kind;
        ToolbarItems.Add(new ToolbarItem("Settings", null, async () => await Navigation.PushAsync(new SettingsPage())));
        search = new SearchBar { Placeholder = "Search " + kind.ToLowerInvariant() };
        search.TextChanged += (_, _) => Refilter(250);
        category.SelectedIndexChanged += (_, _) => { if (!fillingCategories) Refilter(0); };
        favorites.Clicked += (_, _) => { favoritesOnly = !favoritesOnly; Theme.Style(favorites, favoritesOnly); Refilter(0); };

        bool posters = kind != "Live TV";
        grid = new CollectionView
        {
            ItemsLayout = new GridItemsLayout(posters ? 3 : 2, ItemsLayoutOrientation.Vertical) { HorizontalItemSpacing = 8, VerticalItemSpacing = 8 },
            ItemTemplate = new DataTemplate(() => Card(posters)),
            Margin = new Thickness(8, 0),
        };

        var filters = new Grid { Padding = new Thickness(8, 4), ColumnSpacing = 8, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
        filters.Add(favorites, 0); filters.Add(category, 1);
        var body = new Grid { grid, status, spinner };
        var page = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
        page.Add(search, 0, 0); page.Add(filters, 0, 1); page.Add(body, 0, 2); page.Add(new NowPlayingBar(), 0, 3);
        Content = page;
        Library.Changed += () => { if (IsLoaded) Refilter(0); };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (shownVersion == Library.Version) return;
        if (Library.Items.Count == 0) { spinner.IsRunning = spinner.IsVisible = true; status.Text = ""; }
        await Library.EnsureLoadedAsync();
        Refilter(0);
    }

    private View Card(bool posters)
    {
        var image = new Image { Aspect = posters ? Aspect.AspectFill : Aspect.AspectFit, Margin = posters ? 0 : 12 };
        image.SetBinding(Image.SourceProperty, new Binding(nameof(ChannelItem.ArtworkUrl), converter: Artwork));
        var star = new Label { FontSize = 20, TextColor = Theme.Accent, HorizontalOptions = LayoutOptions.End, VerticalOptions = LayoutOptions.Start, Padding = new Thickness(10, 4, 8, 10), Shadow = new Shadow { Brush = Brush.Black, Radius = 4, Opacity = 0.8f } };
        star.SetBinding(Label.TextProperty, new Binding(nameof(ChannelItem.Favorite), converter: new StarConverter()));
        var starTap = new TapGestureRecognizer();
        starTap.Tapped += (_, _) => { if (star.BindingContext is ChannelItem item) star.Text = Library.ToggleFavorite(item) ? "★" : "☆"; shownVersion = Library.Version; };
        star.GestureRecognizers.Add(starTap);
        var picture = new Grid { HeightRequest = posters ? 170 : 86, BackgroundColor = Theme.Raised, Children = { image, star } };

        var title = new Label { FontSize = 13, MaxLines = 2, LineBreakMode = LineBreakMode.TailTruncation };
        title.SetBinding(Label.TextProperty, nameof(ChannelItem.CardTitle));
        var subtitle = Theme.Small(); subtitle.FontSize = 11;
        subtitle.SetBinding(Label.TextProperty, nameof(ChannelItem.CardSubtitle));

        var card = new Border
        {
            StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 10 }, BackgroundColor = Theme.Surface,
            Content = new VerticalStackLayout { Children = { picture, new VerticalStackLayout { Padding = new Thickness(8, 6, 8, 8), Spacing = 2, Children = { title, subtitle } } } },
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => { if (card.BindingContext is ChannelItem item) await Open(item); };
        card.GestureRecognizers.Add(tap);
        return card;
    }

    private async Task Open(ChannelItem item)
    {
        if (item.Episodes.Count > 0) await Navigation.PushAsync(new SeriesPage(item));
        else if (item.Kind == "Movies") await Navigation.PushAsync(new MoviePage(item));
        else await Navigation.PushAsync(new PlayerPage(item));
    }

    private void Refilter(int delay)
    {
        filtering?.Cancel();
        var cts = filtering = new CancellationTokenSource();
        string text = search.Text?.Trim() ?? "";
        string? group = category.SelectedIndex > 0 ? category.SelectedItem as string : null;
        bool onlyFavorites = favoritesOnly;
        int version = Library.Version;
        _ = Task.Run(async () =>
        {
            if (delay > 0) await Task.Delay(delay, cts.Token);
            var inKind = Library.Items.Where(c => c.Kind == kind).ToList();
            var groups = inKind.Select(c => c.Group).Distinct().Order(StringComparer.OrdinalIgnoreCase).ToList();
            IEnumerable<ChannelItem> pick = group == null ? inKind : inKind.Where(c => c.Group == group);
            IEnumerable<ChannelItem> cards = kind == "Series" ? SeriesCatalog.Cards(pick, text) : pick.Where(c => text.Length == 0 || c.Name.Contains(text, StringComparison.OrdinalIgnoreCase));
            if (onlyFavorites) cards = cards.Where(c => c.Favorite);
            var list = cards.ToList();
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (cts.IsCancellationRequested) return;
                FillCategories(groups);
                grid.ItemsSource = list;
                shownVersion = version;
                spinner.IsRunning = spinner.IsVisible = false;
                status.IsVisible = list.Count == 0;
                status.Text = Library.Items.Count == 0 ? (Library.Problem.Length > 0 ? Library.Problem : "The playlists are empty. Add one in Settings.")
                    : onlyFavorites && text.Length == 0 ? "No favorites here yet. Tap ☆ on a card to add one."
                    : inKind.Count == 0 ? $"There's nothing under {kind} in your playlists." : "Nothing matches.";
            });
        }, cts.Token);
    }

    private void FillCategories(List<string> groups)
    {
        var current = category.ItemsSource as IList<string>;
        if (current != null && current.Skip(1).SequenceEqual(groups)) return;
        fillingCategories = true;
        string? selected = category.SelectedItem as string;
        var items = new List<string> { "All categories" }; items.AddRange(groups);
        category.ItemsSource = items;
        category.SelectedIndex = selected != null && items.IndexOf(selected) is var i and > 0 ? i : 0;
        fillingCategories = false;
    }
}

public sealed class StarConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => value is true ? "★" : "☆";
    public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}
