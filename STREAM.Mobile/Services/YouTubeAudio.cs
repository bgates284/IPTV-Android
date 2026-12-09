using YoutubeExplode;
using YoutubeExplode.Videos.Streams;

namespace STREAM.Mobile;

/// <summary>
/// Finds a song's audio-only stream on YouTube (with YoutubeExplode), so the phone's own player can play it like radio:
/// with the screen off, on the lock screen and in the car. This reads YouTube's pages the way its own player does,
/// which YouTube's terms don't allow and which breaks when YouTube changes them; updating YoutubeExplode usually fixes it.
/// The addresses expire after a few hours, so each song is looked up when it starts.
/// </summary>
internal sealed class YouTubeAudio : IMusicSource
{
    private readonly YoutubeClient youtube = new();

    public async Task<string?> GetAudioUrlAsync(string videoId, CancellationToken token)
    {
        var manifest = await youtube.Videos.Streams.GetManifestAsync(videoId, token);
        // AAC in MP4 plays on every phone; Opus in WebM is the fallback.
        var audio = manifest.GetAudioOnlyStreams()
            .OrderByDescending(s => s.Container == Container.Mp4)
            .ThenByDescending(s => s.Bitrate)
            .FirstOrDefault();
        return audio?.Url;
    }
}
