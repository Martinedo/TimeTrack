# Time Tracking App – Plan

A solo desktop time tracking app for Windows.
Minimal Toggl-like experience: track time, manage clients/projects, view reports — all from a single screen.

No auth, no teams, no billing, no tags.

---

## Core Concepts

- **Client** – a person or company you do work for
- **Project** – belongs to a client, the unit you track time against
- **Time Entry** – a recorded block of time linked to a project, with two text fields:
  - **Ticket number** (optional) – e.g. `1234`, `JIRA-5678`, `#42`, or any free-form string
  - **Description** (optional) – free text
  - Both fields may be empty at start and filled in later

---

## UX Flow

The app has a single main screen (Timer View) that also serves as the report view.
Clients & Projects management is a secondary screen reached from the main screen.

### Timer View (main screen)

Layout mirrors the Toggl Track desktop reference screenshot the user provided during planning.
(If we want it in the repo, save it as `other/reference_toggl_layout.png`.)

**Top bar** (always visible):
- Small **ticket number** input on the left ("Ticket #", optional)
- Large **description** input next to it ("What are you working on?", optional)
- Project picker (folder icon) next to the description
- Running timer display (HH:MM:SS)
- Big circular start/stop button on the right
- Window controls (minimize, minimize-to-tray, close)

**Summary strip** (below top bar):
- "TODAY TOTAL HH:MM:SS" on the left
- Filters on the right: client dropdown, project dropdown, date-range preset
  (today, this week, this month, last month, custom)
- When filters are active, the strip label switches from "TODAY TOTAL" to "FILTERED TOTAL"

**Entry list** (main area, scrollable):
- Grouped by day, with a day header showing the date and the day's total (e.g. "Today — 5 h 52 min", "Yesterday — 3 h 32 min", "Wed, 08 Apr — 7 h 59 min")
- Each day group is collapsible
- Within a day, entries are cumulated: same `(ticket number, description, project)` triples are merged into one row
  - A small count badge on the left shows the number of segments merged into that row (e.g. "3")
  - No badge if the row represents a single segment
  - Clicking a cumulated row expands it inline to reveal its individual segments with their start/end times
- Each row shows:
  - Count badge (optional) on the far left
  - **Ticket number** cell (if set) — with a small copy icon at the end of the cell
  - **Description** cell — with a small copy icon at the end of the cell
  - Project name in the project color, " • " client name
  - Total duration on the right
  - Play button on hover
- Copy icons copy the raw text of that field to the clipboard (no formatting, no prefix)
- Play button restarts that entry (copies ticket, description, project — starts a fresh timer)
- Inline edit and delete per row (and per individual segment when expanded)

**Autocomplete / search**:
- Triggered as you type in either the ticket number field or the description field
- Searches across past entries on **both** ticket number and description (substring match, case-insensitive)
- Dropdown shows past `(ticket, description, project)` triples
- Ranked by last used first, then by frequency
- Selecting a suggestion pre-fills ticket number, description and project and starts the timer immediately

**Reports inside the timer view**:
- The filters + date range on the summary strip turn the same entry list into a report
- Total hours for the filtered range shown prominently in the summary strip
- CSV export button on the summary strip (exports the currently filtered entries)
- No separate "Reports" screen — the timer view is the report view

### Clients & Projects Management

- Simple list views with inline or modal create/edit
- Archive toggle instead of hard delete
- Every project belongs to a client
- Color picker for visual distinction in timer view and reports

**Archive semantics**:
- Archived clients and projects are **hidden from pickers and filter dropdowns** (project picker in the top bar, client/project filters on the summary strip, autocomplete suggestions)
- They **remain visible on historical entry rows** — the project name and color still render correctly on past entries, so reports and history stay accurate
- A new timer cannot be started on an archived project; archiving a client archives its projects
- Unarchive is always available from the management screen

**Time entry deletion**: time entries can be **hard-deleted** directly from the row (and from an expanded segment). No soft-delete, no archive — the row is gone.

---

## Running Timer – Persistence

- On **start**: create a time entry with `start_time` set and `end_time = NULL`
- On **stop**: set `end_time`, compute `duration_seconds`
- Handles PC shutdown, app close, and app restart gracefully (running timer is recovered from the DB on next launch)
- Only one running timer at a time
- The user **can edit** the running entry's ticket number, description and project while it is running — changes are saved in place without stopping the timer

---

## Time & Dates

- All timestamps (`start_time`, `end_time`, created/updated) are stored in **UTC** in SQLite as ISO-8601 text
- All display in the UI uses the user's **local** time zone (conversion happens at the view layer)
- Day grouping in the entry list uses **local** calendar days
- Entries that cross **midnight (local time)** are **split** into two segments at 00:00 local, so each segment belongs cleanly to one day
  - Split happens at stop time and also live while a timer runs past midnight
  - The cumulation logic treats the two halves as separate rows on their respective days

---

## Idle Detection

Similar to Toggl desktop: if the user is inactive for longer than a threshold while a timer is running, prompt them on return.

- **Inactivity threshold**: configurable, default 5 minutes
- Inactivity is detected via Windows idle time (last input event: keyboard + mouse)
- When the user comes back and the timer is still running with idle time ≥ threshold, show a modal with three options:
  1. **Discard idle time** — set `end_time` of the current entry to the moment idle started, stop the timer
  2. **Discard idle time and continue** — set `end_time` of the current entry to the moment idle started, then immediately start a new entry with the same ticket / description / project
  3. **Keep idle time** — do nothing, timer keeps running as if the idle never happened
- The modal shows exactly how much idle time was detected and at what clock time it started
- Idle detection runs only while a timer is active
- No idle prompt if the computer was asleep / locked — handle that as a separate "you were away" case with the same three options

---

## Cumulation Logic

- Display-level only – raw entries stay separate in the database
- Group by `(ticket_number, description, project_id, date)` and show as one row
- Empty ticket numbers and empty descriptions group with other empty values (so two entries with blank ticket + "fixes" + same project collapse into one row)
- Sum durations for the grouped row
- Expandable to see individual time segments
- Reports aggregate from raw entries at query time

---

## Autocomplete Behavior

- Triggered after 1–2 characters typed in either the ticket number or the description field
- Source: distinct `(ticket_number, description, project_id)` triples from past entries
- Match is substring, case-insensitive, against both ticket number and description
- Sorted by last used first, then by frequency
- Selecting a suggestion fills ticket number, description and project and starts the timer immediately

---

## Technical Direction

- **Native desktop app for Windows**, built with **Avalonia** (latest stable, 11.x) on **.NET 10** (latest)
- SQLite as the database — a single file stored **next to the app executable** (portable, see below)
  - Access via **EF Core** (with the `Microsoft.EntityFrameworkCore.Sqlite` provider)
  - Schema is managed with **EF Core migrations**; the app runs `Database.Migrate()` on startup so a fresh copy just works
- Single-window app, published as a **self-contained, single-file, portable** `.exe` — no installer, no registry footprint beyond the "Start with Windows" entry
- MVVM via **`CommunityToolkit.Mvvm`** (source generators, lightweight)

### Portable layout

The app is **fully portable** — drop the folder anywhere (USB stick, Dropbox, `C:\Tools\TimeTrack\`, …) and it runs. Everything lives alongside the `.exe`:

```
TimeTrack\
  TimeTrack.exe
  timetrack.db        ← SQLite database
  logs\               ← rolling log files
  backups\            ← default backup folder (overridable in Settings)
```

- No `%APPDATA%` usage — the app resolves its data directory from the executable's own path
- Moving the folder moves all data with it
- Only one user (me), so no multi-user profile handling

### Single-instance enforcement

- On startup the app acquires a **named mutex** (e.g. `Global\TimeTrack.SingleInstance`)
- If the mutex is already held, the second launch does **not** open a new window — it signals the running instance to show/focus its main window and then exits
- Prevents two processes from writing to the same `timetrack.db` or racing on the running timer

---

## Backups

- The user configures a **backup folder** in Settings (absolute path, can be on another drive, network share, OneDrive folder, etc.)
- **Manual backup**: button in Settings — "Back up now" — copies the current `.db` file to the backup folder
- **Automatic backup**:
  - Runs **every hour** while the app is open
  - Only runs if something has changed since the last backup — i.e. a timer is currently running, or any entry/client/project was created/updated/deleted since the last backup
  - Skipped silently if nothing has changed (no empty backups piling up)
- Backup file naming: `timetrack_YYYY-MM-DD_HH-mm.db` (plain copy, no compression, no encryption)
- SQLite backup is done via the online backup API (`SqliteConnection.BackupDatabase`) so it's safe even while the app is writing
- **Retention**: keep the last N backups (default 48 = roughly 2 days of hourly backups), configurable in Settings; older files are pruned automatically after each successful backup
- If the backup folder is unset, unreachable, or write-fails, show a non-blocking warning in the status bar; never block the UI or the running timer
- Backups are never restored automatically — restoring is a manual action (user replaces `timetrack.db` next to the executable while the app is closed)

---

## Settings

A small settings screen reached from the main window (e.g. gear icon in the top bar). Contains:

- **Backup folder** (folder picker, defaults to `./backups` next to the exe) + "Back up now" button + retention count
- **Idle detection threshold** (minutes, default 5)
- **Start with Windows** (on/off) — implemented by writing the executable's absolute path to the per-user `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` registry key; toggling the setting adds or removes that value. No elevation required, no scheduled task, no Startup-folder shortcut.
- **Close to tray vs quit** (on/off, default: close to tray)

Settings are persisted in the SQLite DB in a simple `settings` key/value table.

### Window state persistence

- The app remembers and restores **window size, position, and maximized state** across launches
- Stored in the `settings` table (keys: `window.x`, `window.y`, `window.width`, `window.height`, `window.maximized`)
- On startup, if the saved position is off-screen (e.g. a monitor was unplugged), fall back to centered on the primary monitor
- Saved on window close and on move/resize (debounced)

---

## System Tray

- App has a Windows system tray icon, always present while the app runs
- Icon reflects timer state (e.g. filled when running, outlined when idle)
- Tooltip on hover shows the current running entry and elapsed time
- Left click on the tray icon shows/hides the main window
- Right click opens a small context menu:
  - Show / Hide window
  - Start / Stop timer (operates on the most recent entry)
  - Quit
- Closing the main window minimizes to tray instead of quitting; quit is explicit via the tray menu
- **No additional views inside the tray** — the tray is just a launcher and a status indicator

---

## Decisions

- **Stack**: Avalonia 11.x on **.NET 10** with `CommunityToolkit.Mvvm` and **EF Core** (SQLite provider, migrations on startup) — chosen for user's familiarity with .NET
- **Portable** deployment: single-file self-contained `.exe`, data stored next to the executable; no installer, no `%APPDATA%`
- **Single-instance** enforced via named mutex; a second launch focuses the running window
- Archived clients/projects are hidden from pickers but remain on historical rows; time entries are hard-deleted
- **UTC in storage, local in view**; entries crossing local midnight are split at 00:00
- Running entries are **editable in place** (ticket / description / project) without stopping the timer
- **Start with Windows** via `HKCU\...\Run` registry key
- **Window state** (size / position / maximized) is persisted in the `settings` table and restored on launch
- **No validation** on the ticket number field — free-form string
- **Not** a web app and **not** Dockerized — native Windows desktop only
- Single-screen app: timer + list + filters + reports all live on one view
- Entry list is a continuous scroll grouped by day (Today, Yesterday, Wed 08 Apr, …) — not a single-day view
- Project is required on every entry (use a "General" default if needed)
- Ticket number and description are both optional and may be filled in later
- Cumulated rows show total duration only; individual time ranges visible on expand
- System tray icon is included; the tray is a launcher + status indicator only (no extra views)
- **No** global hotkeys
- Idle detection with discard / discard-and-continue / keep options