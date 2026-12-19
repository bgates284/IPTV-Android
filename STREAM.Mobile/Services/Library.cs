using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace STREAM.Mobile;

/// <summary>What the app remembers between runs (saved as settings.json in the app's own storage).</summary>
public sealed class AppSettings
{
    public List<string> Playlists { get; set; } = new() { Library.DefaultPlaylist };
    /// <summary>The free OMDb key movie descriptions are fetched with; empty when there is none.</summary>
    public string OmdbKey { get; set; } = "";
    /// <summary>Stream addresses of favorite channels, films and episodes.</summary>
    public HashSet<string> Favorites { get; set; } = new(StringComparer.Ordinal);
}

/// <summary>
/// The channels, films and episodes from the M3U playlists in Settings. Each playlist is kept on the phone and
/// fetched again after 12 hours (or from Settings); a playlist that can't be reached is read from that copy.
/// </summary>
public static class Library
{
    public const string DefaultPlaylist = "https://iptv-org.github.io/iptv/index.m3u";
    private static readonly HttpClient http = CreateClient();
    private static Task? loading;

    public static string Folder => FileSystem.AppDataDirectory;
    public static AppSettings Settings { get; } = LoadSettings();
    public static IReadOnlyList<ChannelItem> Items { get; private set; } = Array.Empty<ChannelItem>();
    /// <summary>Playlists that couldn't be fetched or read on the last load; empty when all is well.</summary>
    public static string Problem { get; private set; } = "";
    public static event Action? Changed;
    /// <summary>Goes up whenever the library or a favorite changes, so a page can tell it has to refresh.</summary>
    public static int Version { get; private set; }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("STREAM/1.0");
        return client;
    }

    public static Task EnsureLoadedAsync() => loading ??= LoadAsync(false);
    public static Task ReloadAsync() => loading = LoadAsync(true);

    private static async Task LoadAsync(bool refresh)
    {
        var all = new List<ChannelItem>();
        var failed = new List<string>();
        foreach (string url in Settings.Playlists.ToList())
        {
            string cache = Path.Combine(Folder, "playlist-" + Hash(url) + ".m3u");
            string? text = null;
            try
            {
                if (!refresh && File.Exists(cache) && File.GetLastWriteTimeUtc(cache) > DateTime.UtcNow.AddHours(-12)) text = await File.ReadAllTextAsync(cache);
                else
                {
                    text = await http.GetStringAsync(url);
                    await File.WriteAllTextAsync(cache, text);
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                try { if (File.Exists(cache)) text = await File.ReadAllTextAsync(cache); } catch (IOException) { }
                if (text == null) failed.Add(url);
            }
            if (text != null) { string data = text; all.AddRange(await Task.Run(() => PlaylistParser.Parse(data))); }
        }
        foreach (var item in all) item.Favorite = Settings.Favorites.Contains(item.Url);
        Items = await Task.Run(() => LibrarySort.Order(all));
        Problem = failed.Count == 0 ? "" : "Couldn't load " + string.Join(", ", failed) + ". Check the address and the connection.";
        MainThread.BeginInvokeOnMainThread(() => { Version++; Changed?.Invoke(); });
    }

    /// <summary>Favorites a channel or film, or a whole series (a series card holds its episodes).</summary>
    public static bool ToggleFavorite(ChannelItem item)
    {
        var targets = item.Episodes.Count > 0 ? item.Episodes : new List<ChannelItem> { item };
        bool on = !item.Favorite;
        foreach (var t in targets)
        {
            t.Favorite = on;
            if (on) Settings.Favorites.Add(t.Url); else Settings.Favorites.Remove(t.Url);
        }
        item.Favorite = on;
        Version++;
        SaveSettings();
        return on;
    }

    private static string SettingsPath => Path.Combine(Folder, "settings.json");
    private static AppSettings LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsPath)) return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath)) ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new AppSettings();
    }
    public static void SaveSettings()
    {
        try { File.WriteAllText(SettingsPath, JsonSerializer.Serialize(Settings)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static string Hash(string text) => Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(text)))[..12];
}
