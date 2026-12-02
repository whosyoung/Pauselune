# Pauselune

**English** · [简体中文](README.zh-CN.md) · [日本語](README.ja.md)

A portable Pomodoro timer for Windows 11 with a distraction-free desktop, a floating progress indicator, and optional Spotify playback control.

[Download for Windows](https://github.com/whosyoung/Pauselune/releases/latest)

## Features

- **Focus and breaks.** Start with a 25-minute focus session and a 5-minute break. Adjust both lengths in Settings.
- **Focus desktop.** Show your wallpaper and a floating progress indicator while the timer runs. Minimize other windows when starting or resuming, and choose apps to limit during focus. The desktop stays in place during breaks, when those apps are available again. Pause or quit to restore your regular desktop.
- **Progress and alerts.** Choose from nine floating indicator styles, pick a corner and size, and optionally show minutes and seconds. Set separate alerts for focus and breaks, or use your own MP3 or WAV.
- **Spotify, if you want it.** Save playlists and resume from the last track and position. Pauselune pauses playback on the selected device at the start of a break and resumes the same track at the next focus session if it is still paused there.
- **Three languages.** English, Simplified Chinese, and Japanese. Change the language in Settings to update the interface and quotations. Each quote links to its source and the next quote uses a different author.

## Get started

1. Download the Windows x64 ZIP from Releases, extract it, and run **Pauselune.exe**. Windows 11 and .NET Framework 4.8 or later are required.
2. Click the floating indicator to open the panel. When the timer is paused, right-click the Pauselune icon in the Windows notification area.
3. Open **Settings → Language** to change language. For other changes, click **Save settings**.
4. To quit, use **Quit** at the bottom of the panel. The close button just hides the panel.

If you are upgrading from Focus, quit Focus first. Pauselune can use its existing local settings, playlist bookmarks, and Spotify authorization on the same Windows account.

## Connect Spotify

The timer works offline. For Spotify control, use Spotify Premium, the Spotify desktop app, and your own Spotify developer application.

1. Open the [Spotify Developer Dashboard](https://developer.spotify.com/dashboard) and create or select an app.
2. Add this exact redirect URI to the app settings. See [Spotify's redirect URI documentation](https://developer.spotify.com/documentation/web-api/concepts/redirect_uri).
   
   `http://127.0.0.1:43821/callback`
3. Paste the app's **Client ID** into **Settings → Spotify connection** in Pauselune. Select **Connect / reconnect** and authorize in the browser. Pauselune uses PKCE and requires only the Client ID. See [Spotify's PKCE documentation](https://developer.spotify.com/documentation/web-api/tutorials/code-pkce-flow).
4. Keep Spotify open. In **Music**, refresh devices, select the Windows client, and choose or add a playlist.

Device and playlist access depend on your Spotify account and the developer app's permissions. See [Spotify's Development Mode documentation](https://developer.spotify.com/documentation/web-api/tutorials/february-2026-migration-guide).

## Local data

Pauselune saves settings and playlist bookmarks under `%LOCALAPPDATA%\Pauselune` on a fresh installation. An upgrade can continue to use `%LOCALAPPDATA%\Focus`. Spotify tokens are encrypted for your Windows user account using Windows DPAPI. The release contains no preconfigured Spotify credentials.

## Build from source

From the repository root in Windows PowerShell:

```powershell
.\Build.ps1
.\Build.ps1 -Test
```

The executable is built at `dist\Pauselune.exe`. See the [issue tracker](https://github.com/whosyoung/Pauselune/issues) for bug reports. Include the Pauselune version and steps to reproduce the issue.

Pauselune is an independent project. Spotify handles playback through its own client.
