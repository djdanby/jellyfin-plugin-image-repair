<p align="center"><img src="logo.png" width="420" alt="Image Repair"></p>

# Image Repair – Jellyfin plugin

**Author:** RostigerSpieler · **Jellyfin:** 12.4 (.NET 10)

Image Repair scans all actors and crew members for missing or broken images – the grey tiles in "Cast & Crew" – and re-downloads them from your metadata providers. It can also restore the cast of movies and series that lost it.

## Features

- **Live status page** (Dashboard → Plugins → Image Repair): images checked, movies & series checked, broken images, people without image, titles with broken cast images, titles without cast, fixed images – with progress bar and auto refresh.
- **Buttons:** *Start scan* (read-only), *Scan & repair all*, *Restore missing cast & images*, *Stop*, and repair of a single title – just start typing its name and pick it from the suggestions (poster, year, movie/series).
- **Storage locations:** shows where Jellyfin stores cast & crew images and its other data, for Windows and Docker.
- **Scheduled tasks:** *Repair cast & crew images* (daily 04:00) and *Restore missing cast & images* (manual).
- **Multilingual:** English, German, French, Spanish, Italian, Dutch, Polish and Portuguese. The settings page follows the language selected in Jellyfin, the scheduled tasks follow the server language; anything else falls back to English.
- Works on any Jellyfin 12.4 server – all paths come from Jellyfin itself, nothing is hard-coded.

## What it detects

| Problem | Tile in Jellyfin | Fix |
|---|---|---|
| File missing on disk (database entry points to nothing) | grey | remove dead entry, re-fetch image |
| File empty / too small / not a valid image | grey | delete file, re-fetch image |
| Only remote URL stored, never downloaded | grey | download to local metadata, else re-fetch |
| No image at all | blue silhouette | re-fetch (retried every 14 days if the provider has none) |
| Movie / series without any cast | no cast shown | metadata refresh (existing metadata and images are kept) |

## Install

1. Download `image-repair_<version>.zip` from **Releases**.
2. Stop Jellyfin.
3. Unzip it into a new folder `Image Repair_<version>` inside Jellyfin's `plugins` folder
   (Windows default: `%ProgramData%\Jellyfin\Server\plugins` or `<data dir>\plugins`, Docker: `/config/plugins`).
4. Start Jellyfin → Dashboard → Plugins → **Image Repair**.

## Build

- Windows: run `build\pack.ps1` (needs the .NET 10 SDK). The result is in `dist\`.
- `tools\PluginErstellen` contains a small launcher (`Plugin erstellen.exe`) that runs the build with a double click and can copy the plugin into a local Jellyfin.

## API (admin only)

`GET /ImageRepair/Status`, `GET /ImageRepair/Paths`, `POST /ImageRepair/Scan`, `POST /ImageRepair/RepairAll`, `POST /ImageRepair/RestoreCast`, `POST /ImageRepair/Item/{id}`, `POST /ImageRepair/Cancel`
