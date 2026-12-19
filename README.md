# STREAM for Android

A native Android version of STREAM (the IPTV dashboard in the `IPTV` repo), built with .NET MAUI.

## What's in it

- **Live TV, Movies, Series** from your M3U playlists (Settings, top right), with search, a category filter and
  favorites (☆ on a card). Movies and series open to a page with the
  description, rating and cast; series also list their episodes by season, with each episode's description. Video plays full screen in Media3 (ExoPlayer),
  which handles HLS, MPEG-TS and the usual file formats; Back stops it.
- **Radio** from Radio Browser: the most-played stations, search by name or genre, and favorite stations.
- **Music**: a home screen of recommendations (trending songs, charts, playlists, new albums), search for songs,
  playlists and albums, favorites, recently played, your own playlists (a playlist or album you find can be saved as
  one), a queue, and "keep playing similar songs". **Songs don't play yet**; see below.
- **Android Auto.** `PlaybackService` is also a media library (`MediaLibraryService`), so with the phone plugged
  into the car STREAM appears on the car's display. It lists favorite stations, popular stations and favorite TV
  channels (the sound only, since cars don't show video while driving). Voice search ("play jazz on STREAM") finds
  stations, and the steering wheel buttons pause and play. Android Auto only lists apps installed from the Play Store
  unless **Unknown sources** is turned on: in the Android Auto settings on the phone, tap *Version* about ten times to
  unlock the developer settings, then turn on *Unknown sources* from the ⋮ menu.
- **Playing with the screen off.** Everything plays through one player held by `PlaybackService`, a Media3
  `MediaLibraryService` that runs in the foreground while something plays. Radio and music keep going with the screen
  off or another app open, with controls in the notification shade and on the lock screen, and pause for calls or
  when headphones are unplugged.

Not ported yet: YouTube, Games, Kids, Themes, TMDb banners and cast photos on the details pages, the Live TV language filter, News,
watch history and resume.

## Descriptions

Series information comes from TVmaze, with no setup. Movie information comes from OMDb and needs a free key: get one
at [omdbapi.com](https://www.omdbapi.com/apikey.aspx) and enter it under Settings → Movie descriptions. Only titles
are sent. When a name in the playlist fits several titles, the page asks which one it is and remembers the answer.
Unlike the desktop app, series always use TVmaze, even with an OMDb key.

## Music playback

The music catalog (search, home screen, playlists and albums) comes from YouTube Music's public listings
(`Shared/MusicCatalog.cs`, the same code as the desktop and web apps). Playing a song needs an address for its audio,
which `MusicPlayer.Source` (an `IMusicSource`) supplies. `Services/YouTubeAudio.cs` finds each song's audio-only
stream on YouTube with [YoutubeExplode](https://github.com/Tyrrrz/YoutubeExplode), and the phone's own player
(Media3) plays it like radio: with the screen off, on the lock screen and through the media notification.

This reads YouTube's pages the way its own player does, which YouTube's terms don't allow, and it breaks when YouTube
changes them. When every song says it "couldn't be played", update the YoutubeExplode package first. The desktop and
web apps play songs through YouTube's own player instead (a hidden WebView2 or embed).

## Shared code

`Shared/` holds copies of files from `IPTV/STREAM` (`PlaylistParser.cs`, `SeriesCatalog.cs`, `RadioDirectory.cs`,
`MusicCatalog.cs`, `MovieCatalog.cs`, `SeriesMetadataClient.cs`, `OmdbMetadataClient.cs`). Copy them again when those change.

## Build

Needs the .NET 10 SDK with the Android workload (`dotnet workload install android maui-android`), a JDK (17+) and the
Android SDK (API 36). Visual Studio's Android tools install all three.

```
cd STREAM.Mobile
dotnet publish -c Release -p:AndroidSdkDirectory="C:\Program Files (x86)\Android\android-sdk" -p:JavaSdkDirectory="C:\Program Files\Android\openjdk\jdk-21.0.8"
```

The installable APK is `STREAM.Mobile/bin/Release/net10.0-android/publish/com.stream.iptv-Signed.apk`. Without a
keystore of your own it is signed with the Android debug key, which is fine for your own phone, but an update signed
with a different key won't install over it (uninstall first).

## Put it on a phone

1. On the phone: Settings → About phone → tap **Build number** 7 times, then in Developer options turn on
   **USB debugging**.
2. Connect it by USB and accept the "Allow USB debugging?" prompt.
3. `adb install -r STREAM.Mobile/bin/Release/net10.0-android/publish/com.stream.iptv-Signed.apk`
   (`adb` is in the Android SDK's `platform-tools`).

Or copy the APK to the phone (Drive, email, a download link), open it, and allow installing apps from that source.
