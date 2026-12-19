using System.ComponentModel;
using Microsoft.Maui.Controls.Shapes;

namespace STREAM.Mobile;

/// <summary>A show: its poster, Play (from the first episode), favorite, description, and the episodes by season.</summary>
public sealed class SeriesPage : ContentPage
{
    /// <summary>An episode's row. Its name, details and description fill in once the show's information arrives.</summary>
    private sealed class EpisodeRow(ChannelItem item) : INotifyPropertyChanged
    {
        public ChannelItem Item => item;
        public string Title { get; private set; } = item.CardTitle;
        public string Details { get; private set; } = "";
        public string Description { get; private set; } = "";
        public bool HasDetails => Details.Length > 0;
        public bool HasDescription => Description.Length > 0;
        public event PropertyChangedEventHandler? PropertyChanged;

        public void Fill(EpisodeMetadata? e)
        {
            Title = e?.Name.Length > 0 ? $"E{item.EpisodeNumber:00}  ·  {e.Name}" : item.CardTitle;
            Details = e == null ? "" : Metadata.Line(e.AirDate, e.Runtime.Length > 0 ? e.Runtime + " min" : "", e.Rating.Length > 0 ? "★ " + e.Rating : "");
            Description = e?.Description ?? "";
            foreach (string name in new[] { nameof(Title), nameof(Details), nameof(Description), nameof(HasDetails), nameof(HasDescription) })
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    private sealed class Season : List<EpisodeRow>
    {
        public string Name { get; }
        public Season(string name, IEnumerable<EpisodeRow> episodes) : base(episodes) => Name = name;
    }

    private readonly TitleInfo<SeriesMetadata> about;

    public SeriesPage(ChannelItem show)
    {
        Title = show.Name;
        var picture = new Image { Source = Theme.Image(show.ArtworkUrl), Aspect = Aspect.AspectFill };
        var poster = new Border
        {
            StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 10 }, WidthRequest = 110, HeightRequest = 165, BackgroundColor = Theme.Raised,
            Content = picture,
        };
        var play = new Button { Text = "▶  Play", BackgroundColor = Theme.Accent, TextColor = Theme.Background, CornerRadius = 20, HeightRequest = 40, FontAttributes = FontAttributes.Bold };
        var first = SeriesCatalog.FirstEpisode(show.Episodes);
        play.Clicked += async (_, _) => { if (first != null) await Navigation.PushAsync(new PlayerPage(first)); };
        var favorite = Theme.Chip(show.Favorite ? "★ Favorite" : "☆ Favorite", show.Favorite);
        favorite.Clicked += (_, _) => { bool on = Library.ToggleFavorite(show); favorite.Text = on ? "★ Favorite" : "☆ Favorite"; Theme.Style(favorite, on); };
        int seasons = show.Episodes.Select(e => e.SeasonNumber).Where(s => s.HasValue).Distinct().Count();
        var info = new VerticalStackLayout
        {
            Spacing = 8, VerticalOptions = LayoutOptions.End,
            Children = { Theme.Title(show.Name, 22), Theme.Small(show.Episodes.Count + " episodes" + (seasons > 0 ? $" · {seasons} season{(seasons == 1 ? "" : "s")}" : "")), play, favorite },
        };
        var top = new Grid { ColumnSpacing = 16, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
        top.Add(poster, 0); top.Add(info, 1);

        var rows = show.Episodes.Select(e => new EpisodeRow(e)).ToList();
        TitleInfo<SeriesMetadata>? view = null;
        about = view = new TitleInfo<SeriesMetadata>
        {
            Search = () => Metadata.Series.Search(MovieCatalog.Lookup(show.Name).Title, CancellationToken.None),
            Details = m => Metadata.Series.Details(m.Id, CancellationToken.None),
            Remembered = () => Metadata.Series.SelectedId(show) is { } id ? new SeriesMetadata { Id = id } : null,
            Remember = m => Metadata.Series.Remember(show, m.Id),
            IsExact = m => Metadata.IsExactMatch(show.Name, m),
            Label = m => m.MatchLabel,
            Apply = m =>
            {
                string Fact(string label) => Metadata.Fact(m.Facts, label);
                static string Year(string date) => date.Length >= 4 ? date[..4] : "";
                string start = Year(m.Premiered), end = Year(Fact("Ended")), rating = Fact("TVmaze rating");
                string years = start.Length == 0 || end == start ? start : end.Length > 0 ? $"{start} – {end}" : Fact("Status") == "Running" ? start + " – present" : start;
                if (m.Poster.Length > 0) picture.Source = Theme.Image(m.Poster);
                view!.Show(string.Join("\n", new[] { Metadata.Line(rating.Length > 0 ? "★ " + rating : "", years, Fact("Network")), Fact("Genres") }.Where(l => l.Length > 0)), m.Description, m.Cast);
                var episodes = m.Episodes.Where(e => e.Number.HasValue).GroupBy(e => (e.Season, e.Number)).ToDictionary(g => g.Key, g => g.First());
                foreach (var row in rows)
                    row.Fill(row.Item.SeasonNumber is { } season && episodes.TryGetValue((season, row.Item.EpisodeNumber), out var episode) ? episode : null);
            },
        };
        var header = new VerticalStackLayout { Padding = 16, Spacing = 16, Children = { top, about } };

        var list = new CollectionView
        {
            Header = header,
            IsGrouped = true,
            ItemsSource = rows.GroupBy(r => SeriesCatalog.SeasonLabel(r.Item.SeasonNumber)).Select(g => new Season(g.Key, g)).ToList(),
            GroupHeaderTemplate = new DataTemplate(() =>
            {
                var label = Theme.Title("", 17); label.Padding = new Thickness(16, 18, 16, 6);
                label.SetBinding(Label.TextProperty, nameof(Season.Name));
                return label;
            }),
            ItemTemplate = new DataTemplate(() =>
            {
                var name = new Label { FontSize = 15, MaxLines = 2, LineBreakMode = LineBreakMode.TailTruncation };
                name.SetBinding(Label.TextProperty, nameof(EpisodeRow.Title));
                var details = Theme.Small();
                details.SetBinding(Label.TextProperty, nameof(EpisodeRow.Details)); details.SetBinding(IsVisibleProperty, nameof(EpisodeRow.HasDetails));
                var description = new Label { FontSize = 13, TextColor = Theme.Muted };
                description.SetBinding(Label.TextProperty, nameof(EpisodeRow.Description)); description.SetBinding(IsVisibleProperty, nameof(EpisodeRow.HasDescription));
                var row = new Grid { Padding = new Thickness(16, 12), ColumnSpacing = 12, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
                row.Add(new VerticalStackLayout { Spacing = 4, Children = { name, details, description } }, 0);
                row.Add(new Image { Source = "play.png", WidthRequest = 20, HeightRequest = 20 }, 1);
                var tap = new TapGestureRecognizer();
                tap.Tapped += async (_, _) => { if (row.BindingContext is EpisodeRow episode) await Navigation.PushAsync(new PlayerPage(episode.Item)); };
                row.GestureRecognizers.Add(tap);
                return row;
            }),
        };
        var page = new Grid { RowDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        page.Add(list, 0, 0); page.Add(new NowPlayingBar(), 0, 1);
        Content = page;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await about.LoadAsync();
    }
}
