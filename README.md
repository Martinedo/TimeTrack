# TimeTrack

A personal timer app.

This is a personal project, intentionally vibe-coded to learn some coding models features.

See [other/first_Plan.md](other/first_Plan.md) for the full design.

## Requirements

- Windows 10/11
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (preview or later)

## Build

From the repo root:

```bash
dotnet build src/TimeTrack/TimeTrack.csproj -c Release
```

## Run (dev)

```bash
dotnet run --project src/TimeTrack/TimeTrack.csproj
```

## Publish a portable build

The app is designed to be fully portable — a single folder with the `.exe`, SQLite DB, and backups.

```bash
dotnet publish src/TimeTrack/TimeTrack.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

The output lands in `./publish/`. Copy that folder anywhere you like (USB stick, `C:\Tools\TimeTrack\`, OneDrive, …) and run `TimeTrack.exe`. All data — `timetrack.db`, `logs/`, `backups/` — lives next to the executable.

## Install

There is no installer. "Installing" is just copying the published folder to a location of your choice. To launch on sign-in, open **Settings → Windows → Start with Windows** inside the app; it writes the exe path to `HKCU\…\Run`.

## Data

- `timetrack.db` — SQLite, next to the exe. EF Core migrations run on first launch.
- `backups/` — default auto-backup folder, configurable in Settings. Hourly automatic backups (only when something changed), plus a **Back up now** button.
- `logs/` — rolling log files.

## Import from Toggl

In the app: **⋮ → Import Toggl CSV…** and select a Toggl CSV export. The importer reads only the columns TimeTrack supports (Client, Project, Description, Start/End date+time), upserts missing clients/projects, and splits a leading numeric token from the description into the ticket field.
