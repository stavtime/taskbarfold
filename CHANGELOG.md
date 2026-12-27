# Changelog

All notable changes to this project are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and the project uses [semantic versioning](https://semver.org/).

## [Unreleased]

## [1.1.1] — 2026-12-27

### Added

- **Support the developer** in Preferences opens the same T-Bank donation page as
  the website in your default browser. The button is available in English and Russian.

## [1.1.0] — 2026-12-27

### Added

- A native Windows launcher opens pinned groups without loading the managed runtime
  for every click. Keep both executables together in the portable package.
- Setup and upgrades preserve group shortcuts and start-up preferences. The installer
  is available in Russian and English.
- Optional usage reporting with an explicit choice in settings. Change the choice in
  Preferences at any time. App names, paths and search queries stay on the computer.
- **Emoji group icons.** Pick an emoji for a group from a quick palette or type your own
  (`Win`+`.`). Rendered in full colour through Direct2D with `ENABLE_COLOR_FONT` —
  GDI+ and WPF both draw colour fonts as flat black silhouettes, so neither could be
  used. Multi-codepoint sequences (skin tones, ZWJ families) shape correctly.
- The settings window shows the real tile, produced by the same code that writes the
  `.ico`, rather than an approximation drawn with WPF text.
- Group icons are rebuilt automatically when the emoji, colour or name changes, and every
  shortcut that uses them — including the copy Windows made when the group was pinned —
  is repointed at the new file. Icon files carry a content hash in their name, because
  Explorer caches icons by path and would otherwise keep drawing the old picture.
- Icons are also reconciled at startup, so a config edited or restored while the resident
  was not running heals itself.
- **Refresh pinned taskbar icons** in the tray menu, for the one case Windows will not
  handle on its own (see the README).
- Every save now keeps the previous configuration as `groups.json.bak`.

### Changed

- **A new interface in the Windows 11 style.** Settings sit on Mica with a navigation pane,
  card sections, toggle switches and a separate Preferences page; the group's name is edited
  in place next to its real tile, and the pin action sits beside it. Every stock control —
  text boxes, sliders, combo boxes, lists, scroll bars, menus, tooltips and the tray menu —
  has a Fluent style instead of the Windows 7 look. The flyout shows the group's name, rounder
  tiles and a search box with an icon.
- **Russian translation.** The interface follows the Windows display language: Russian when
  Windows is in Russian, English otherwise. Log messages stay in English.
- **A click on a pinned group is faster.** The executable is now published with ReadyToRun
  and without single-file compression, which takes the signalling round trip from about
  130 ms to about 70 ms. The executable grows from 63 MB to 156 MB
  on disk; the portable zip barely changes, from 58 MB to 63 MB.
- **Opening a group is faster still.** Tiles and their decoded icons are kept between
  openings while the group is unchanged, instead of being rebuilt every time; this takes an
  eight-icon group from about 23 ms to about 7 ms and removes the periodic 30–40 ms stalls
  from garbage collection. The tiles are also built in the background after start-up, so the
  first opening of the session is as fast as the rest.
- The flyout now hides before the application starts rather than after, and hands the right
  to take the foreground to the new process, so it no longer lingers while the shell launches
  it. A failed launch brings the flyout back with the explanation.
- The open animation is 90 ms instead of 120 ms.
- The tray icon is created after the request listener is up, so a click that started the
  resident is answered sooner. Start-up timings are written to the log.

- **Update notifications that lead somewhere.** The tray notification is now clickable and
  opens the download page, and settings shows the running version, a **Check now** button
  that ignores the daily throttle, and the result of the last check.
- The update check reads a static `latest.json` from the project site instead of the
  GitHub API, whose 60-requests-per-hour-per-IP limit would silently break checking for
  everyone in an office behind one address. Only absolute HTTPS links from the feed are
  ever opened, and an unparseable version is treated as "no update".
- `DisableUpdateCheck` and `UpdateFeedUrl` policies under
  `HKLM\SOFTWARE\Policies\TaskbarFold`, so a managed deployment can silence the check or
  point at its own feed.
- A failed check no longer counts against the daily throttle, so a machine that was
  offline in the morning does not wait another day.

### Fixed

- **Group icons on the taskbar kept reverting.** Colour emoji were drawn on some runs and
  not on others, because the Direct2D interop declared `BeginDraw`, `Clear` and `DrawText`
  as returning an HRESULT when they return nothing, so leftover data in the return register
  was read as a failure. When that happened the tile quietly fell back to the group's initial.
  The icon file was also named after the rendered pixels, so each such flip produced a new
  file, deleted the old one and left the pinned button pointing at nothing. Rendering is now
  reliable, the file name follows the group's appearance instead, a failed render keeps the
  current icon, and the last few superseded icons stay on disk.
- An application that had moved, typically through an update, was searched for across the
  disk on the UI thread every time its group opened and again when it was launched, and the
  new path was never kept. That added about 240 ms to each opening. The search now runs in
  the background, the new path is saved the first time it is found, and a search that found
  nothing is not repeated for ten minutes unless you choose **Find it again**.
- Clicking a pinned group while the resident was not running waited 1.5 seconds on a pipe
  that could not exist before starting it. The resident now starts right away.
- Searching installed applications now matches the application id as well as the display
  name. Codex is listed by Windows as "ChatGPT", so searching for "codex" found nothing.
- Editing a group's name or emoji and immediately selecting another group discarded the
  edit; the delayed bindings that caused it were removed and the save is debounced instead.
- Group and shortcut rows reported their view-model type name to accessibility tools.

## [0.1.0] — 2026-07-27

First working build. Covers milestones M0 through M5 of `PROJECT.md`.

### Added

- **Groups.** Create, rename, duplicate and delete taskbar mini-folders. Each group
  keeps an immutable GUID, so renaming it never breaks an existing taskbar pin.
- **Flyout.** Borderless window with a configurable icon grid, per-group colour and
  opacity, Windows 11 acrylic backdrop where available, and a 120 ms fade-and-slide.
- **Resident process.** A tray process holds a pre-created window per group. A pinned
  shortcut runs `TaskbarFold.exe --group <GUID>`, which sends the id and cursor
  position over a per-user named pipe and exits without creating any UI.
- **Multi-monitor and DPI.** Per-monitor v2 awareness; the flyout is placed against the
  taskbar of the monitor holding the cursor, derived per monitor rather than from the
  primary taskbar, and works with an auto-hidden taskbar.
- **Icons.** Extracted through `IShellItemImageFactory`, which returns the largest asset
  the shell has and covers Store apps as well as files. Cached as PNG under
  `%APPDATA%`, invalidated by the source file's timestamp and size.
- **Store apps.** Enumerated from `shell:AppsFolder` with their AppUserModelIDs, and
  launched through the shell — no executable path required, no elevation.
- **Keyboard.** Type-to-search, arrow navigation, Enter to launch, Escape to clear then
  close, digits 1–9 for quick launch, and optional global hotkeys per group.
- **Drag and drop.** Reorder icons inside the flyout itself, and drop files from
  Explorer straight into a group in settings.
- **Broken shortcuts.** A moved application is searched for by file name and rebound
  instead of turning into a permanent broken icon.
- **Pinning.** One button generates the `.lnk` with the group's AppUserModelID and a
  multi-resolution icon, then opens Explorer with it selected. The file is edited in
  place on later changes, because recreating it would drop the taskbar pin.
- **Themes.** Light and dark, following the Windows setting by default.
- **Updates.** Checked asynchronously at most once a day; nothing on the UI path waits.
- **Config.** Single `groups.json` under `%APPDATA%\TaskbarFold`, written atomically,
  versioned and migrated, with corrupt files quarantined rather than discarded.
- Portable zip and a per-user Inno Setup installer that never requests elevation.

### Known limitations

- Pinning to the taskbar cannot be automated. Windows 10 and 11 removed the API and
  the registry workarounds break with feature updates, so the final drag is manual.
- The acrylic backdrop needs Windows 11 build 22621 or newer; older systems get a
  solid colour with transparency.

[Unreleased]: https://github.com/stavtime/taskbarfold/compare/v1.1.1...HEAD
[1.1.1]: https://github.com/stavtime/taskbarfold/releases/tag/v1.1.1
[1.1.0]: https://github.com/stavtime/taskbarfold/releases/tag/v1.1.0
[0.1.0]: https://github.com/stavtime/taskbarfold/releases/tag/SOFT
