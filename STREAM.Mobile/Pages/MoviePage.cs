using Microsoft.Maui.Controls.Shapes;

namespace STREAM.Mobile;

/// <summary>A movie: its poster, Play, favorite, description, rating and cast.</summary>
public sealed class MoviePage : ContentPage
{
    private readonly TitleInfo<MovieMetadata> info;
    private readonly Button settings = Theme.Chip("Open Settings");

    public MoviePage(ChannelItem movie)
    {
        Title = movie.Name;
        var poster = new Image { Source = Theme.Image(movie.ArtworkUrl), Aspect = Aspect.AspectFill };
        var name = Theme.Title(movie.Name, 22);
        var play = new Button { Text = "▶  Play", BackgroundColor = Theme.Accent, TextColor = Theme.Background, CornerRadius = 20, HeightRequest = 40, FontAttributes = FontAttributes.Bold };
        play.Clicked += async (_, _) => await Navigation.PushAsync(new PlayerPage(movie));
        var favorite = Theme.Chip(movie.Favorite ? "★ Favorite" : "☆ Favorite", movie.Favorite);
        favorite.Clicked += (_, _) => { bool on = Library.ToggleFavorite(movie); favorite.Text = on ? "★ Favorite" : "☆ Favorite"; Theme.Style(favorite, on); };
        settings.HorizontalOptions = LayoutOptions.Start;
        settings.Clicked += async (_, _) => await Navigation.PushAsync(new SettingsPage());

        TitleInfo<MovieMetadata>? view = null;
        info = view = new TitleInfo<MovieMetadata>
        {
            Search = () => Metadata.Movies.SearchMovies(movie.Name, CancellationToken.None),
            Details = m => Metadata.Movies.MovieDetails(m.ImdbId, CancellationToken.None),
            Remembered = () => Metadata.Movies.SelectedMovieId(movie) is { Length: > 0 } id ? new MovieMetadata { ImdbId = id } : null,
            Remember = m => Metadata.Movies.RememberMovie(movie, m.ImdbId),
            IsExact = m => MovieCatalog.IsExactMatch(movie.Name, m),
            Label = m => m.MatchLabel,
            Apply = m =>
            {
                string Fact(string label) => Metadata.Fact(m.Facts, label);
                string rating = Fact("IMDb rating");
                name.Text = m.Year.Length > 0 ? $"{m.Name} ({m.Year})" : m.Name;
                if (m.Poster.Length > 0) poster.Source = Theme.Image(m.Poster);
                view!.Show(string.Join("\n", new[] { Metadata.Line(rating.Length > 0 ? "★ " + rating : "", Fact("Certificate"), Fact("Runtime")), Fact("Genres") }.Where(l => l.Length > 0)), m.Description, m.Cast);
            },
        };

        var side = new VerticalStackLayout { Spacing = 8, VerticalOptions = LayoutOptions.End, Children = { name, play, favorite } };
        var header = new Grid { ColumnSpacing = 16, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
        header.Add(new Border { StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 10 }, WidthRequest = 110, HeightRequest = 165, BackgroundColor = Theme.Raised, Content = poster }, 0);
        header.Add(side, 1);
        var page = new Grid { RowDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        page.Add(new ScrollView { Content = new VerticalStackLayout { Padding = 16, Spacing = 16, Children = { header, info, settings } } }, 0, 0);
        page.Add(new NowPlayingBar(), 0, 1);
        Content = page;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        // Checked each time, so coming back from Settings with a key loads the description.
        settings.IsVisible = !Metadata.Movies.IsConfigured;
        if (Metadata.Movies.IsConfigured) await info.LoadAsync();
        else info.Message("Movie descriptions, ratings and cast come from OMDb, which needs a free key. Add it in Settings.");
    }
}
