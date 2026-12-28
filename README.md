<div align="center">

<img src="docs/icon.png" width="96" height="96" alt="BetterRadio icon">

# BetterRadio

**A lightweight internet radio player for Windows**

Now-playing info · song history · tray & notifications · tiny per-user install

![Version](https://img.shields.io/badge/version-2.0.4-38bdf8?style=flat-square)
![Platform](https://img.shields.io/badge/platform-Windows-0c2d42?style=flat-square)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.x-512bd4?style=flat-square)

<br>

[![Download BetterRadio](https://img.shields.io/badge/⬇%20Download-BetterRadio--Setup.exe-38bdf8?style=for-the-badge)](https://github.com/IliasSysiouras/BetterRadio/releases/latest/download/BetterRadio-Setup.exe)

<sub>Version 2.0.4 · Windows</sub>

</div>

---

## Features

| | |
|---|---|
| 🎵 **Now playing** | Reads song titles from ICY in-band metadata, Icecast `status-json`, SHOUTcast v2 `/stats` and SHOUTcast v1 `/7.html`, and remembers which method works for each stream |
| 🕘 **Song history** | Last 20 songs of the session; click any entry to copy it |
| 📋 **Copy & Spotify** | Copy the current song (`Ctrl+C`) or search it on Spotify in one click |
| ⭐ **Station management** | Add, edit, delete, favorite, and drag to reorder; optional logos and per-station accent colours |
| 💾 **Backup** | Export and import your station list as `.json` (import merges and skips duplicates) |
| 🔔 **Tray & notifications** | System tray icon, close-to-tray, and a Windows toast on every song change |
| 🖼️ **Taskbar controls** | Play/pause and mute buttons in the taskbar thumbnail |
| 😴 **Sleep timer** | 15 / 30 / 60 minutes with a 20-second fade-out |
| 🔇 **Smart mute** | After 60 s muted, the stream is stopped so it doesn't keep downloading |
| 🖥️ **Polished window** | Borderless dark UI, DPI-aware, single instance, waveform visualizer |

## Install

1. **[Download BetterRadio-Setup.exe](https://github.com/IliasSysiouras/BetterRadio/releases/latest/download/BetterRadio-Setup.exe)** and run it. It's a per-user install, so no admin rights are needed.
2. Launch **Better Radio** from the Start Menu or desktop.
3. Click **+ Add station** and paste a direct stream URL.

> **"Windows protected your PC"?** The installer isn't code-signed yet, so SmartScreen may warn about it. Click **More info → Run anyway**.
> To verify the download, compare its SHA-256 (`Get-FileHash .\BetterRadio-Setup.exe` in PowerShell)
> with the one on the [latest release](https://github.com/IliasSysiouras/BetterRadio/releases/latest) page.

> **Finding streams:** look for a direct MP3/AAC link on the station's website, or browse [radio-browser.info](https://www.radio-browser.info).

**Requirements:** Windows with .NET Framework 4.x and Windows Media Player.
On Windows **N** / **KN** editions, install the *Media Feature Pack* first, since playback uses the WMP engine.

## Station pack: Greek radio 🇬🇷

Want a ready-made list? **[greek-stations.json](stations/greek-stations.json)** has 45 Greek stations, all tested November 2026:

- **Online-only (27):** Athens Party, Velvet FM, Akous Deluxe, Akous 80s, Vanilla Radio (Main, Smooth, Deep, Fresh), Psyndora Chillout and Psytrance, OFF Radio, Mondo Bongo, movement.radio, Geko, 7000FM, Trance Athena, Sky Radio, Rare Net Radio, Must Cafe, Bar Legend, Blues Radio, Metalradio.gr, Dreamer Radio, Pueblo Vista, ΕΡΤ Web Jazz, ΕΡΤ Vintage Radio, Radio Art Chillout
- **FM (18):** ΕΡΤ Πρώτο, Δεύτερο, Τρίτο, Kosmos, ΕΡΑ Σπορ, ΣΚΑΪ, Αθήνα 9.84, Παραπολιτικά, Sfera, Pepper, Ρυθμός, Kiss 92.9, Love Radio, Best, Rock FM, Rebel, Imagine 89.7 and Metropolis 95.5 (Θεσσαλονίκη)

**To add them:**
1. **[⬇ Download greek-stations.zip](https://github.com/IliasSysiouras/BetterRadio/raw/main/stations/greek-stations.zip)**, then right-click it and choose **Extract All…**.
2. In BetterRadio, open **Settings (⚙) → Stations backup → Import…** and pick `greek-stations.json`.

Stations you already have are skipped. Stream addresses change from time to time; if one stops working, edit it or remove it.

## Keyboard shortcuts

| Key | Action |
|---|---|
| <kbd>Space</kbd> | Play / pause |
| <kbd>M</kbd> | Mute / unmute |
| <kbd>↑</kbd> <kbd>↓</kbd> | Volume up / down |
| <kbd>PgUp</kbd> <kbd>PgDn</kbd> | Previous / next station |
| <kbd>Ctrl</kbd>+<kbd>C</kbd> | Copy current song |

## Your data

Everything is stored per user in `%APPDATA%\BetterRadio\`:

| File | Contents |
|---|---|
| `stations.json` | Station list: name, stream URL, colour, favorite, logo |
| `settings.txt` | Volume, last station, autoplay, notifications, close-to-tray |

**Moving to another PC:** *Settings → Stations backup → Export…* on the old PC, then *Import…* on the new one.
To keep your settings too, copy the whole `%APPDATA%\BetterRadio` folder across.

## Build from source

You need the **.NET Framework 4.x** compiler (ships with Windows) and **[NSIS 3.x](https://nsis.sourceforge.io)**.

```cmd
git clone https://github.com/IliasSysiouras/BetterRadio.git
cd BetterRadio
build.cmd
```

This produces `BetterRadio.exe` in the repo folder and `BetterRadio-Setup.exe` one level up.

## How it works

BetterRadio is two files:

- **`BetterRadio.cs`**: a small C# WinForms host. It handles the window, tray, notifications, file I/O and now-playing lookups, and exposes a bridge to the UI through `window.external`.
- **`BetterRadio.html`**: the entire UI in one self-contained file, rendered by the embedded browser control (IE11 engine, so ES5 only). Audio plays through the Windows Media Player ActiveX control.

Everything that comes from stations, imported files or stream servers is treated as untrusted. It is parsed with `JSON.parse` only, escaped before rendering, and URLs are restricted to `http`/`https`. These checks run in C# as well as in JavaScript.

## Code signing

Windows releases are built from this public repository by GitHub Actions. Once the project's [SignPath Foundation](https://signpath.org/) open-source application is approved, release artifacts are Authenticode-signed:

> Free code signing provided by [SignPath.io](https://signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

See the [Code signing policy](CODE_SIGNING_POLICY.md) for maintainer roles and scope.

## Uninstall

Go to *Windows Settings → Apps → Better Radio*, or run `Uninstall.exe` in `%LOCALAPPDATA%\Programs\BetterRadio\`.
Your stations and settings in `%APPDATA%\BetterRadio` are left in place.
