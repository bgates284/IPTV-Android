# STREAM for Android

A native Android version of STREAM (the IPTV dashboard in the `IPTV` repo), built with .NET MAUI.

## What's in it

- **Live TV, Movies, Series** from your M3U playlists (Settings, top right), with search, a category filter and
  favorites (☆ on a card). Series open to their episodes by season. Video plays full screen in Media3 (ExoPlayer),
  which handles HLS, MPEG-TS and the usual file formats; Back stops it.
- **Radio** from Radio Browser: the most-played stations, search by name or genre, and favorite stations.
- **Music**: a home screen of recommendations (trending songs, charts, playlists, new albums), search for songs,
  playlists and albums, favorites, recently played, your own playlists (a playlist or album you find can be saved as
  one), a queue, and "keep playing similar songs". **Songs don't play yet**; see below.
- **Playing with the screen off.** Everything plays through one player held by `PlaybackService`, a Media3
  `MediaSessionService` that runs in the foreground while something plays. Radio and music keep going with the screen
  off or another app open, with controls in the notification shade and on the lock screen, and pause for calls or
  when headphones are unplugged.

Not ported yet: YouTube, Games, Kids, Themes, the details pages (TVmaze/OMDb/TMDb), the Live TV language filter, News,
watch history and resume.

## Music playback

The music catalog (search, home screen, playlists and albums) comes from YouTube Music's public listings
(`Shared/MusicCatalog.cs`, the same code as the desktop and web apps). Playing a song needs an address for its audio,
which `MusicPlayer.Source` (an `IMusicSource`) supplies. This build has no source, so tapping a song says playback
isn't set up. The desktop and web apps play songs through YouTube's own player instead (a hidden WebView2 or embed).

## Shared code

`Shared/` holds copies of files from `IPTV/STREAM` (`PlaylistParser.cs`, `SeriesCatalog.cs`, `RadioDirectory.cs`,
`MusicCatalog.cs`). Copy them again when those change.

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
