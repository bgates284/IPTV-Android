using System.Text.Json;
using Track = STREAM.MusicCatalog.Track;

namespace STREAM.Mobile;

internal sealed class MusicPlaylist
{
    public string Name { get; set; } = "";
    public List<Track> Tracks { get; set; } = new();
}

/// <summary>Favorites, recently played songs and the user's playlists, saved as music.json in the app's storage.</summary>
internal sealed class MusicLibrary
{
    public List<Track> Favorites { get; set; } = new();
    public List<Track> Recent { get; set; } = new();
    public List<MusicPlaylist> Playlists { get; set; } = new();
    public bool Autoplay { get; set; } = true;

    public static MusicLibrary Current { get; } = Load();
    public static event Action? Changed;
    private static string FilePath => Path.Combine(FileSystem.AppDataDirectory, "music.json");

    public bool IsFavorite(Track t) => Favorites.Any(f => f.id == t.id);
    public bool ToggleFavorite(Track t)
    {
        bool on = !IsFavorite(t);
        if (on) Favorites.Insert(0, t); else Favorites.RemoveAll(f => f.id == t.id);
        Save();
        return on;
    }
    public void AddRecent(Track t)
    {
        Recent.RemoveAll(r => r.id == t.id);
        Recent.Insert(0, t);
        if (Recent.Count > 100) Recent.RemoveRange(100, Recent.Count - 100);
        Save();
    }
    public MusicPlaylist NewPlaylist(string name, IEnumerable<Track>? tracks = null)
    {
        var list = new MusicPlaylist { Name = name, Tracks = tracks?.ToList() ?? new() };
        Playlists.Add(list);
        Save();
        return list;
    }
    public void AddTo(MusicPlaylist list, Track t)
    {
        if (list.Tracks.All(x => x.id != t.id)) list.Tracks.Add(t);
        Save();
    }

    private static MusicLibrary Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<MusicLibrary>(File.ReadAllText(FilePath)) ?? new(); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new MusicLibrary();
    }
    public void Save()
    {
        try { File.WriteAllText(FilePath, JsonSerializer.Serialize(this)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Changed?.Invoke();
    }
}

/// <summary>
/// Turns a song into an address the player can play. This build has none: see the README ("Music playback").
/// </summary>
internal interface IMusicSource
{
    Task<string?> GetAudioUrlAsync(string videoId, CancellationToken token);
}

/// <summary>The music queue: plays songs one after another and, when the queue runs out, similar songs.</summary>
internal static class MusicPlayer
{
    public static readonly HttpClient Http = MusicCatalog.CreateClient();
    /// <summary>Where songs' audio comes from; null means music can be browsed and saved but not played.</summary>
    public static IMusicSource? Source { get; set; } = new YouTubeAudio();
    public static List<Track> Queue { get; } = new();
    public static int Index { get; private set; } = -1;
    public static Track? Current => Index >= 0 && Index < Queue.Count ? Queue[Index] : null;
    public static bool IsActive => Playback.Current?.Kind == "Music";
    /// <summary>Something to tell the user ("can't be played", …).</summary>
    public static event Action<string>? Message;
    private static CancellationTokenSource? resolving;
    private static int failuresInARow;

    static MusicPlayer()
    {
        Playback.Ended += () => { if (IsActive) _ = NextAsync(); };
        Playback.Failed += (why) => { if (IsActive && Current is { } t) { Message?.Invoke($"“{t.title}” couldn't be played."); _ = NextAsync(skipFailure: true); } };
    }

    public static Task PlayAsync(IReadOnlyList<Track> tracks, int index, bool shuffle = false)
    {
        var list = tracks.ToList();
        if (list.Count == 0) return Task.CompletedTask;
        if (shuffle) { var first = list[index]; list.RemoveAt(index); list = list.OrderBy(_ => Random.Shared.Next()).ToList(); list.Insert(0, first); index = 0; }
        Queue.Clear(); Queue.AddRange(list);
        failuresInARow = 0;
        return PlayAtAsync(index);
    }
    public static void PlayNext(Track t) { if (Current == null) { _ = PlayAsync(new[] { t }, 0); return; } Queue.Insert(Index + 1, t); }
    public static void AddToQueue(Track t) { if (Current == null) { _ = PlayAsync(new[] { t }, 0); return; } Queue.Add(t); }

    public static async Task NextAsync(bool skipFailure = false)
    {
        if (skipFailure && ++failuresInARow >= 5) { Message?.Invoke("Several songs in a row couldn't be played, so playback stopped."); Playback.Stop(); return; }
        if (Index + 1 < Queue.Count) { await PlayAtAsync(Index + 1); return; }
        if (MusicLibrary.Current.Autoplay && Current is { } last)
        {
            try
            {
                var more = (await MusicCatalog.RadioAsync(Http, last.id)).Where(t => Queue.All(q => q.id != t.id)).ToList();
                if (more.Count > 0) { Queue.AddRange(more); await PlayAtAsync(Index + 1); return; }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException) { }
        }
        Playback.Stop();
    }
    public static Task PreviousAsync()
    {
        if (Playback.Position > TimeSpan.FromSeconds(3) || Index <= 0) { Playback.SeekTo(TimeSpan.Zero); return Task.CompletedTask; }
        return PlayAtAsync(Index - 1);
    }

    private static async Task PlayAtAsync(int index)
    {
        if (index < 0 || index >= Queue.Count) return;
        Index = index;
        var t = Queue[index];
        if (Source == null) { Message?.Invoke("Music can be browsed and saved, but playing songs isn't set up in this build yet."); return; }
        resolving?.Cancel();
        var cts = resolving = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        string? url = null;
        try { url = await Source.GetAudioUrlAsync(t.id, cts.Token); }
        catch (Exception) { } // unavailable, region-locked, or YouTube changed its pages: skipped below
        if (cts.IsCancellationRequested && resolving != cts) return; // another song was chosen meanwhile
        if (url == null) { Message?.Invoke($"“{t.title}” couldn't be played."); await NextAsync(skipFailure: true); return; }
        Playback.Play(url, new NowPlaying(t.title, t.artist, t.thumb, "Music", false));
        MusicLibrary.Current.AddRecent(t);
        failuresInARow = 0;
    }
}
