using Android.App;
using Android.Content;
using Android.Content.PM;
using AndroidX.Concurrent.Futures;
using AndroidX.Media3.Common;
using AndroidX.Media3.Session;
using Google.Common.Util.Concurrent;
// ResolvableFuture is the simplest way to hand Media3 a finished result; it is marked internal-but-public by AndroidX.
#pragma warning disable XAOBS001
using LibrarySession = AndroidX.Media3.Session.MediaLibraryService.MediaLibrarySession;

namespace STREAM.Mobile;

/// <summary>
/// The media service that holds <see cref="Playback"/>'s player. Media3 runs it in the foreground while something
/// plays, with the media notification and lock-screen controls, so Android doesn't stop the sound when the screen
/// turns off or another app is opened.
/// <para>
/// It is also a media library that Android Auto browses: the car's screen lists favorite and popular radio stations
/// and favorite TV channels (the sound only, as cars don't show video while driving), and voice search finds stations.
/// </para>
/// </summary>
[Service(Exported = true, ForegroundServiceType = ForegroundService.TypeMediaPlayback)]
[IntentFilter(new[] { "androidx.media3.session.MediaLibraryService", "android.media.browse.MediaBrowserService" })]
public class PlaybackService : MediaLibraryService
{
    private LibrarySession? session;

    public override void OnCreate()
    {
        base.OnCreate();
        // Tapping the notification opens the app where it was.
        var open = new Intent(this, typeof(MainActivity)).SetFlags(ActivityFlags.SingleTop);
        var pending = PendingIntent.GetActivity(this, 0, open, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
        session = new LibrarySession.Builder(this, Playback.Exo, new CarLibrary()).SetSessionActivity(pending)!.Build()!;
        AddSession(session);
    }

    public override LibrarySession? OnGetSessionFromMediaLibraryService(MediaSession.ControllerInfo? controllerInfo) => session;
    public override MediaSession? OnGetSession(MediaSession.ControllerInfo? controllerInfo) => session;

    // Swiping the app away keeps the music going; with nothing playing the service ends with it.
    public override void OnTaskRemoved(Intent? rootIntent)
    {
        // Swiping the app away stops a film or channel (there is nothing left to watch it on).
        if (Playback.Current?.IsVideo == true) Playback.Stop();
        if (!Playback.Exo.PlayWhenReady || Playback.Exo.MediaItemCount == 0) StopSelf();
    }

    public override void OnDestroy()
    {
        session?.Release();
        session = null;
        base.OnDestroy();
    }
}

/// <summary>What the car's screen can browse and play. Station and channel ids are their stream addresses.</summary>
internal sealed class CarLibrary : Java.Lang.Object, LibrarySession.ICallback
{
    private const string Root = "root", RadioFavorites = "radio-favorites", RadioPopular = "radio-popular", TvFavorites = "tv-favorites";
    private static readonly RadioDirectory Radio = new(Path.Combine(FileSystem.AppDataDirectory, "radio"));
    // Everything listed so far, so a station picked on the car's screen (sent back by id only) can be played.
    private static readonly Dictionary<string, ChannelItem> Known = new();
    private readonly Dictionary<string, List<ChannelItem>> searches = new();

    public IListenableFuture OnGetLibraryRoot(LibrarySession? session, MediaSession.ControllerInfo? browser, MediaLibraryService.LibraryParams? @params)
        => Done(LibraryResult.OfItem(Folder(Root, "STREAM", MediaMetadata.MediaTypeFolderMixed), @params));

    public IListenableFuture OnGetItem(LibrarySession? session, MediaSession.ControllerInfo? browser, string? mediaId)
        => Done(Known.TryGetValue(mediaId ?? "", out var item) ? LibraryResult.OfItem(Playable(item), null) : LibraryResult.OfError(LibraryResult.ResultErrorBadValue));

    public IListenableFuture OnGetChildren(LibrarySession? session, MediaSession.ControllerInfo? browser, string? parentId, int page, int pageSize, MediaLibraryService.LibraryParams? @params)
        => Later(async () =>
        {
            if (parentId == Root)
                return LibraryResult.OfItemList(new List<MediaItem>
                {
                    Folder(RadioFavorites, "Favorite stations", MediaMetadata.MediaTypeFolderRadioStations),
                    Folder(RadioPopular, "Popular stations", MediaMetadata.MediaTypeFolderRadioStations),
                    Folder(TvFavorites, "Favorite TV (sound only)", MediaMetadata.MediaTypeFolderTvChannels),
                }, @params);
            List<ChannelItem> items = parentId switch
            {
                RadioFavorites => Radio.LoadFavorites(),
                RadioPopular => await Radio.Popular(CancellationToken.None),
                TvFavorites => await FavoriteChannelsAsync(),
                _ => new(),
            };
            return LibraryResult.OfItemList(Page(items, page, pageSize), @params);
        });

    // Voice search ("play jazz radio on STREAM") and the car's search box.
    public IListenableFuture OnSearch(LibrarySession? session, MediaSession.ControllerInfo? browser, string? query, MediaLibraryService.LibraryParams? @params)
        => Later(async () =>
        {
            query ??= "";
            var found = await Radio.Search(query, CancellationToken.None);
            lock (searches) searches[query] = found;
            session?.NotifySearchResultChanged(browser!, query, found.Count, @params);
            return LibraryResult.OfVoid();
        });

    public IListenableFuture OnGetSearchResult(LibrarySession? session, MediaSession.ControllerInfo? browser, string? query, int page, int pageSize, MediaLibraryService.LibraryParams? @params)
        => Later(async () =>
        {
            List<ChannelItem>? found;
            query ??= "";
            lock (searches) searches.TryGetValue(query, out found);
            found ??= await Radio.Search(query, CancellationToken.None);
            return LibraryResult.OfItemList(Page(found, page, pageSize), @params);
        });

    // A controller (the car) asks to play items it knows only by id: give them their stream addresses.
    public IListenableFuture OnAddMediaItems(MediaSession? mediaSession, MediaSession.ControllerInfo? controller, IList<MediaItem>? mediaItems)
    {
        var resolved = new List<MediaItem>();
        foreach (var requested in mediaItems ?? [])
        {
            if (requested.MediaId is { } id && Known.TryGetValue(id, out var item)) resolved.Add(Playable(item));
        }
        if (resolved.Count > 0 && Known.TryGetValue(resolved[0].MediaId!, out var first))
        {
            Playback.Adopt(Info(first));
            if (first.Kind == "Radio") Radio.CountClick(first.StationId);
        }
        return Done(resolved);
    }

    private static async Task<List<ChannelItem>> FavoriteChannelsAsync()
    {
        await Library.EnsureLoadedAsync();
        return Library.Items.Where(i => i.Kind == "Live TV" && Library.Settings.Favorites.Contains(i.Url)).ToList();
    }

    private static List<MediaItem> Page(List<ChannelItem> items, int page, int pageSize)
    {
        var shown = pageSize > 0 ? items.Skip(page * pageSize).Take(pageSize) : items;
        return shown.Select(Playable).ToList();
    }

    private static NowPlaying Info(ChannelItem c) => c.Kind == "Radio"
        ? new NowPlaying(c.Name, c.CardSubtitle, c.ArtworkUrl, "Radio", false)
        : new NowPlaying(c.Name, c.Group, c.ArtworkUrl, c.Kind, false);

    private static MediaItem Folder(string id, string title, int type) => new MediaItem.Builder()
        .SetMediaId(id)!
        .SetMediaMetadata(new MediaMetadata.Builder().SetTitle(title)!.SetIsBrowsable(Java.Lang.Boolean.True)!.SetIsPlayable(Java.Lang.Boolean.False)!.SetMediaType(Java.Lang.Integer.ValueOf(type))!.Build())!
        .Build()!;

    private static MediaItem Playable(ChannelItem c)
    {
        lock (Known) Known[c.Url] = c;
        var info = Info(c);
        return Playback.Item(c.Url, info, c.Url, c.Kind == "Radio" ? MediaMetadata.MediaTypeRadioStation : MediaMetadata.MediaTypeVideo);
    }

    private static IListenableFuture Done(Java.Lang.Object? result)
    {
        var future = ResolvableFuture.Create()!;
        future.Set(result);
        return future;
    }

    private static IListenableFuture Done(List<MediaItem> items) => Done(new Java.Util.ArrayList(items));

    /// <summary>A result that arrives later; network failures come back as an error the car shows.</summary>
    private static IListenableFuture Later(Func<Task<LibraryResult?>> work)
    {
        var future = ResolvableFuture.Create()!;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try { future.Set(await work()); }
            catch (Exception) { future.Set(LibraryResult.OfError(LibraryResult.ResultErrorIo)); }
        });
        return future;
    }
}
