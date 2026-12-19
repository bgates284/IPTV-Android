namespace STREAM.Mobile;

/// <summary>
/// The facts, description and cast on a movie's or show's page. Finds the title online, remembers the match, and lets
/// the user pick another one when the playlist's name is ambiguous or the match is wrong.
/// </summary>
internal sealed class TitleInfo<T> : VerticalStackLayout where T : class
{
    private readonly Label facts = Theme.Small(), description = new() { FontSize = 15, LineHeight = 1.2 }, cast = Theme.Small();
    private readonly Button choose = Theme.Chip("Choose match");
    private List<T> matches = new();
    private bool busy, loaded, offered;

    public required Func<Task<List<T>>> Search { get; init; }
    public required Func<T, Task<T>> Details { get; init; }
    /// <summary>The match remembered from before, or null.</summary>
    public required Func<T?> Remembered { get; init; }
    public required Action<T> Remember { get; init; }
    public required Func<T, bool> IsExact { get; init; }
    public required Func<T, string> Label { get; init; }
    /// <summary>Shows a result on the page, through <see cref="Show"/>.</summary>
    public required Action<T> Apply { get; init; }

    public TitleInfo()
    {
        Spacing = 10;
        facts.MaxLines = 4; cast.MaxLines = 4;
        choose.HorizontalOptions = LayoutOptions.Start;
        choose.Clicked += async (_, _) => await ChooseAsync();
        Children.Add(facts); Children.Add(description); Children.Add(cast); Children.Add(choose);
        facts.IsVisible = cast.IsVisible = choose.IsVisible = false;
    }

    public void Show(string factLines, string text, string castText)
    {
        facts.Text = factLines; facts.IsVisible = factLines.Length > 0;
        description.Text = text.Length > 0 ? text : "No description available.";
        description.TextColor = text.Length > 0 ? Theme.Text : Theme.Muted;
        var names = CastMember.FromText(castText).Select(c => c.Name).Distinct().Take(10).ToList();
        cast.Text = "Cast: " + string.Join(", ", names); cast.IsVisible = names.Count > 0;
    }

    public void Message(string text) { description.Text = text; description.TextColor = Theme.Muted; }

    /// <summary>Loads the information, unless it's already here or waiting for the user to choose a match.</summary>
    public async Task LoadAsync()
    {
        if (loaded || offered) return;
        await RunAsync(async () =>
        {
            var match = Remembered();
            if (match == null)
            {
                matches = await Task.Run(Search);
                var exact = matches.Where(IsExact).ToList();
                if (exact.Count != 1)
                {
                    offered = matches.Count > 0;
                    choose.IsVisible = offered;
                    Message(offered ? "Several titles could be this one. Choose the match to see its description." : "No description was found for this title.");
                    return;
                }
                match = exact[0];
            }
            await LoadDetailsAsync(match);
        });
    }

    private async Task LoadDetailsAsync(T match)
    {
        var result = await Task.Run(() => Details(match));
        Remember(match);
        Apply(result);
        loaded = true;
        choose.Text = "Wrong title?"; choose.IsVisible = true;
    }

    private async Task ChooseAsync()
    {
        T? picked = null;
        // Not over a description that's already showing: the search is only for the list of other titles.
        if (matches.Count == 0 && !await RunAsync(async () => matches = await Task.Run(Search), quiet: true)) return;
        if (matches.Count == 0) { App.Toast("No other titles were found."); return; }
        if (Shell.Current.CurrentPage is not { } page) return;
        string? answer = await page.DisplayActionSheetAsync("Which one is it?", "Cancel", null, matches.Select(Label).ToArray());
        picked = matches.FirstOrDefault(m => Label(m) == answer);
        if (picked != null) await RunAsync(() => LoadDetailsAsync(picked), quiet: loaded);
    }

    private async Task<bool> RunAsync(Func<Task> work, bool quiet = false)
    {
        if (busy) return false;
        busy = true;
        if (!quiet) Message("Loading description…");
        try { await work(); return true; }
        // Whatever goes wrong here, the title can still be played.
        catch (Exception ex)
        {
            string why = ex is HttpRequestException && typeof(T) == typeof(MovieMetadata) ? ex.Message : "The description couldn't be loaded. Check the connection.";
            if (quiet) App.Toast(why); else Message(why);
            return false;
        }
        finally { busy = false; }
    }
}
