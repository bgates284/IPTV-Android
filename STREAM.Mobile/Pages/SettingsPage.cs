namespace STREAM.Mobile;

/// <summary>The M3U playlists the library is built from.</summary>
public sealed class SettingsPage : ContentPage
{
    private readonly VerticalStackLayout playlists = new() { Spacing = 8 };
    private readonly Entry address = new() { Placeholder = "https://example.com/playlist.m3u", Keyboard = Keyboard.Url, BackgroundColor = Theme.Surface };
    private readonly Label status = Theme.Small();

    public SettingsPage()
    {
        Title = "Settings";
        status.MaxLines = 6;
        var add = Theme.Chip("Add", true);
        add.Clicked += async (_, _) => await AddAsync();
        address.Completed += async (_, _) => await AddAsync();
        var reload = Theme.Chip("Reload playlists now");
        reload.Clicked += async (_, _) => await ReloadAsync();
        var entryRow = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        entryRow.Add(address, 0); entryRow.Add(add, 1);
        var omdbKey = new Entry { Placeholder = "OMDb key", Text = Library.Settings.OmdbKey, IsSpellCheckEnabled = false, IsTextPredictionEnabled = false, BackgroundColor = Theme.Surface };
        void SaveKey()
        {
            Library.Settings.OmdbKey = omdbKey.Text?.Trim() ?? "";
            Library.SaveSettings();
            App.Toast(Library.Settings.OmdbKey.Length > 0 ? "OMDb key saved." : "OMDb key removed.");
        }
        var saveKey = Theme.Chip("Save", true);
        saveKey.Clicked += (_, _) => SaveKey();
        omdbKey.Completed += (_, _) => SaveKey();
        var getKey = Theme.Chip("Get a free key");
        getKey.Clicked += async (_, _) => await Launcher.Default.OpenAsync("https://www.omdbapi.com/apikey.aspx");
        var keyRow = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        keyRow.Add(omdbKey, 0); keyRow.Add(saveKey, 1);
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16, Spacing = 12,
                Children =
                {
                    Theme.Title("Playlists", 18),
                    new Label { Text = "Live TV, Movies and Series come from these M3U playlists. Each is kept on the phone and fetched again every 12 hours.", TextColor = Theme.Muted, FontSize = 13 },
                    playlists, entryRow, reload, status,
                    Theme.Title("Movie descriptions", 18),
                    new Label { Text = "Descriptions, ratings and cast for movies come from OMDb, which needs a free key. Series don't need one.", TextColor = Theme.Muted, FontSize = 13 },
                    keyRow, getKey,
                    Theme.Title("About", 18),
                    new Label { Text = "STREAM for Android " + AppInfo.Current.VersionString + ". Radio stations come from Radio Browser (radio-browser.info). Music search and recommendations come from YouTube Music's public listings. Series information comes from TVmaze (tvmaze.com) and movie information from OMDb (omdbapi.com).", TextColor = Theme.Muted, FontSize = 13 },
                },
            },
        };
        Build();
    }

    private void Build()
    {
        playlists.Children.Clear();
        foreach (string url in Library.Settings.Playlists)
        {
            var remove = new ImageButton { Source = "close.png", WidthRequest = 36, HeightRequest = 36, Padding = 8, BackgroundColor = Colors.Transparent };
            remove.Clicked += async (_, _) =>
            {
                if (!await DisplayAlertAsync("Remove playlist", url, "Remove", "Cancel")) return;
                Library.Settings.Playlists.Remove(url);
                Library.SaveSettings();
                Build();
                await ReloadAsync();
            };
            var row = new Grid { Padding = new Thickness(12, 6, 4, 6), BackgroundColor = Theme.Surface, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
            row.Add(new Label { Text = url, FontSize = 13, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.CharacterWrap }, 0);
            row.Add(remove, 1);
            playlists.Add(row);
        }
        if (Library.Settings.Playlists.Count == 0) playlists.Add(Theme.Small("No playlists. Add one below."));
        status.Text = Library.Problem;
    }

    private async Task AddAsync()
    {
        string url = address.Text?.Trim() ?? "";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) { status.Text = "Enter an http or https address."; return; }
        if (!Library.Settings.Playlists.Contains(url)) Library.Settings.Playlists.Add(url);
        Library.SaveSettings();
        address.Text = "";
        Build();
        await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        status.Text = "Loading…";
        await Library.ReloadAsync();
        status.Text = Library.Problem.Length > 0 ? Library.Problem : $"Loaded {Library.Items.Count:N0} channels, films and episodes.";
    }
}
