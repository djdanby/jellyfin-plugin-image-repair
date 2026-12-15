<p align="center"><img src="logo.png" width="420" alt="Image Repair"></p>

# Image Repair – Jellyfin plugin

[![Jellyfin 12.4](https://img.shields.io/badge/Jellyfin-12.4-00a4dc?style=for-the-badge&logo=jellyfin&logoColor=white)](#install)
[![Total downloads](https://img.shields.io/github/downloads/djdanby/jellyfin-plugin-image-repair/total?style=for-the-badge&logo=github&label=Total%20downloads)](https://github.com/djdanby/jellyfin-plugin-image-repair/releases)
[![GitHub stars](https://img.shields.io/github/stars/djdanby/jellyfin-plugin-image-repair?style=for-the-badge&logo=github&label=Stars&color=f5c518)](https://github.com/djdanby/jellyfin-plugin-image-repair/stargazers)

**Author:** RostigerSpieler · **Jellyfin:** 12.4 (.NET 10)

> [!CAUTION]
> **🚧 Work in progress – this plugin is still in testing.**
> It works, but it has only been tested on a few servers so far. Please **create a backup first** (button *Create backup now* on the plugin page, or back up your Jellyfin `data` folder) and report problems via *Issues*.
>
> **🚧 In Entwicklung – dieses Plugin befindet sich noch in der Testphase.**
> Es funktioniert, wurde bisher aber nur auf wenigen Servern getestet. Bitte vor der ersten Reparatur **ein Backup erstellen** (Knopf *Backup jetzt erstellen* auf der Plugin-Seite oder den Jellyfin-Ordner `data` sichern) und Probleme über *Issues* melden.

Image Repair scans all actors and crew members for missing or broken images – the grey tiles in "Cast & Crew" – and re-downloads them from your metadata providers. It can also restore the cast of movies and series that lost it.

**Before** – grey tiles, the actor images are missing:

<p align="center"><img src="docs/preview-missing-images.png" alt="Before: grey tiles in Cast &amp; Crew marked as missing images"></p>

**After** – one scan & repair later, every actor has a photo again:

<p align="center"><img src="docs/preview-fixed-images.png" alt="After: the same tiles repaired by Image Repair"></p>

## Features

- **Live status page** (Dashboard → Plugins → Image Repair): images checked, movies & series checked, broken images, people without image, titles with broken cast images, titles without cast, fixed images – with progress bar and auto refresh.
- **Buttons:** *Start scan* (read-only), *Scan & repair all*, *Restore missing cast & images*, *Stop*, and repair of a single title – just start typing its name and pick it from the suggestions (poster, year, movie/series).
- **One-click backup:** creates a backup of the Jellyfin database (optionally with images & metadata) using Jellyfin's own backup service – recommended before the first repair. Lists existing backups; restore via Dashboard → Backups.
- **Storage locations:** shows where Jellyfin stores cast & crew images and its other data, for Windows and Docker.
- **Scheduled tasks:** *Repair cast & crew images* (daily 04:00) and *Restore missing cast & images* (manual).
- **Multilingual:** English, German, French, Spanish, Italian, Dutch, Polish and Portuguese. The settings page follows the server language by default and has a language selector at the top to pick another one; the scheduled tasks follow the server language; anything else falls back to English.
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

### Option 1 – Plugin repository (recommended, with updates)

Repository URL:

```
https://raw.githubusercontent.com/djdanby/jellyfin-plugin-image-repair/main/manifest.json
```

1. In Jellyfin open **Dashboard → Plugins → Repositories** (in the catalog: ⚙ / *Manage repositories*).
2. Click **+**, enter the name `Image Repair` and the URL above, then **Save**.
3. Open the **Catalog**, find **Image Repair** (category *Metadata*) and click **Install**.
4. **Restart Jellyfin.** Then open Dashboard → Plugins → **Image Repair**.

New versions appear automatically under Plugins → *Updates* (or are installed automatically if auto-update is enabled for the plugin).

### Option 2 – Manual

1. Download `image-repair_<version>.zip` from **Releases**.
2. Stop Jellyfin.
3. Unzip it into a new folder `Image Repair_<version>` inside Jellyfin's `plugins` folder
   (Windows default: `%ProgramData%\Jellyfin\Server\plugins` or `<data dir>\plugins`, Docker: `/config/plugins`).
   Remove the folder of an older version.
4. Start Jellyfin → Dashboard → Plugins → **Image Repair**.

### Installation auf Deutsch

**Über das Plugin-Repository (empfohlen, mit automatischen Updates):**

1. In Jellyfin **Dashboard → Plugins → Repositorys** öffnen (im Katalog: ⚙ / *Repositorys verwalten*).
2. Auf **+** klicken, als Name `Image Repair` und als URL
   `https://raw.githubusercontent.com/djdanby/jellyfin-plugin-image-repair/main/manifest.json` eintragen, **Speichern**.
3. Im **Katalog** unter *Metadaten* **Image Repair** auswählen und **Installieren** klicken.
4. **Jellyfin neu starten** und unter Dashboard → Plugins → **Image Repair** öffnen.

**Manuell:** Die ZIP-Datei unter **Releases** herunterladen, Jellyfin stoppen, den Inhalt in einen Ordner `Image Repair_<Version>` im `plugins`-Ordner von Jellyfin entpacken (alten Versionsordner entfernen) und Jellyfin starten.

## API (admin only)

`GET /ImageRepair/Status`, `GET /ImageRepair/Paths`, `GET /ImageRepair/Backups`, `POST /ImageRepair/Backup?metadata=false`, `POST /ImageRepair/Scan`, `POST /ImageRepair/RepairAll`, `POST /ImageRepair/RestoreCast`, `POST /ImageRepair/Item/{id}`, `POST /ImageRepair/Cancel`
