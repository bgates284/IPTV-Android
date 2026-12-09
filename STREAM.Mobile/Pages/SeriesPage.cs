using Microsoft.Maui.Controls.Shapes;

namespace STREAM.Mobile;

/// <summary>A show: its poster, Play (from the first episode), favorite, and the episodes by season.</summary>
public sealed class SeriesPage : ContentPage
{
    private sealed class Season : List<ChannelItem>
    {
        public string Name { get; }
        public Season(string name, IEnumerable<ChannelItem> episodes) : base(episodes) => Name = name;
    }

    public SeriesPage(ChannelItem show)
    {
        Title = show.Name;
        var poster = new Border
        {
            StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 10 }, WidthRequest = 110, HeightRequest = 165, BackgroundColor = Theme.Raised,
            Content = new Image { Source = Theme.Image(show.ArtworkUrl), Aspect = Aspect.AspectFill },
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
        var header = new Grid { Padding = 16, ColumnSpacing = 16, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
        header.Add(poster, 0); header.Add(info, 1);

        var list = new CollectionView
        {
            Header = header,
            IsGrouped = true,
            ItemsSource = show.Episodes.GroupBy(e => SeriesCatalog.SeasonLabel(e.SeasonNumber)).Select(g => new Season(g.Key, g)).ToList(),
            GroupHeaderTemplate = new DataTemplate(() =>
            {
                var label = Theme.Title("", 17); label.Padding = new Thickness(16, 18, 16, 6);
                label.SetBinding(Label.TextProperty, nameof(Season.Name));
                return label;
            }),
            ItemTemplate = new DataTemplate(() =>
            {
                var name = new Label { FontSize = 15, MaxLines = 2, LineBreakMode = LineBreakMode.TailTruncation };
                name.SetBinding(Label.TextProperty, nameof(ChannelItem.CardTitle));
                var row = new Grid { Padding = new Thickness(16, 12), ColumnSpacing = 12, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
                row.Add(name, 0);
                row.Add(new Image { Source = "play.png", WidthRequest = 20, HeightRequest = 20 }, 1);
                var tap = new TapGestureRecognizer();
                tap.Tapped += async (_, _) => { if (row.BindingContext is ChannelItem episode) await Navigation.PushAsync(new PlayerPage(episode)); };
                row.GestureRecognizers.Add(tap);
                return row;
            }),
        };
        var page = new Grid { RowDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        page.Add(list, 0, 0); page.Add(new NowPlayingBar(), 0, 1);
        Content = page;
    }
}
