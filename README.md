# TaskbarFold

[Русский сайт](https://taskbarfold.duckapps.ru/) · [Interactive demo](https://taskbarfold.duckapps.ru/en/) · [Download](https://github.com/stavtime/taskbarfold/releases/latest) · [Support development](https://taskbarfold.duckapps.ru/en/#support)

Group shortcuts on the Windows 10 and 11 taskbar. Click a pinned group to see its
apps in a compact flyout. Click an icon to launch the app and close the flyout.

Four groups on the taskbar instead of thirty icons. The interface is in English and Russian,
following the Windows display language.

![The flyout](docs/screenshots/flyout-en.png)

## Why

[`tjackenpacken/taskbar-groups`](https://github.com/tjackenpacken/taskbar-groups) solved
this problem and was abandoned in January 2021 — WinForms on .NET Framework 4.7.2,
written before Windows 11 existed. TaskbarFold is a fresh implementation of the same
idea, with the things that made the original frustrating addressed directly:

| taskbar-groups | TaskbarFold |
|---|---|
| A cold process start on every click | A tray resident with the window already built |
| No DPI awareness, sizes in raw pixels | Per-monitor v2, every size in DIP |
| Monitor index computed incorrectly | Taskbar edge derived per monitor from its work area |
| A group's identity is its name | Immutable GUID, with the display name separate |
| Config next to the .exe, needs UAC | `%APPDATA%\TaskbarFold`, never elevated |
| Blocking HTTP request in a UI constructor | Update check is async and throttled to daily |
| Pinning takes four manual steps | One button, then a single drag |
| Icon order only via the settings window | Drag to reorder inside the flyout |
| No search | Type to filter, digits 1–9 to launch |
| A broken path is a permanent broken icon | Relocated applications are found and rebound |

Site: [taskbarfold.duckapps.ru](https://taskbarfold.duckapps.ru/en/)
([по-русски](https://taskbarfold.duckapps.ru/)).

## Install

Grab the installer or the portable zip from
[Releases](https://github.com/stavtime/taskbarfold/releases). The installer is per-user
and never asks for administrator rights. Extract both portable files to the same folder.
`TaskbarFold.exe` includes its .NET runtime and `TaskbarFold.Launcher.exe` handles group clicks.
Keep the two files together when moving or updating the portable app.

## Use

1. Run `TaskbarFold.exe`. Settings open and the app sits in the tray.
2. **New group** (the **+** next to *Groups*) → name the group, pick a colour, set the
   number of columns. For the icon, pick an emoji, type your own (`Win`+`.` opens the
   Windows emoji panel), or choose an image file. Without either, the tile shows the
   group's initial.
3. Add shortcuts: **Add file…**, drag them in from Explorer, or double-click an entry in
   **Installed applications** (Store apps included).
4. **Pin to taskbar**. Explorer opens with the generated `.lnk` selected — drag it onto
   the taskbar, or right-click it and choose *Pin to taskbar*.

Clicking the pinned button opens the flyout. Inside it:

| Key | Action |
|---|---|
| Type any letter | Filter the group |
| `1`–`9` | Launch by position |
| Arrows | Move the selection |
| `Enter` | Launch the selection |
| `Esc` | Clear the filter, then close |
| Right-click a tile | Run as administrator, open file location, remove |
| Drag a tile | Reorder, saved immediately |

### Changing the icon of a group that is already pinned

Editing a group's emoji, colour or name rebuilds its `.ico` immediately and repoints both
the generated shortcut and the copy Windows made when you pinned it. New pins, the Start
menu and Explorer all show the new icon straight away.

A button that is **already on the taskbar** is the exception: Explorer keeps its picture
in its own taskband cache and does not reload it when the shortcut changes — neither
`SHChangeNotify` nor `ie4uinit -show` dislodges it. Use **Refresh pinned taskbar icons**
in the tray menu, which offers to restart Explorer, or simply sign out and back in.

### Why pinning is not one click

Windows 10 and 11 deliberately removed the API for pinning to the taskbar, and the
registry and `LayoutModification.xml` workarounds are unreliable and break with feature
updates. Rather than ship something that quietly stops working, TaskbarFold prepares the
shortcut correctly — with the group's own `AppUserModelID` and a multi-resolution icon —
and hands it to you highlighted in Explorer. The last drag is yours.

## Optional usage statistics

TaskbarFold starts with usage reporting off. The first time you open settings, you can
allow or decline it. You can change your choice in **Preferences → Privacy**. The choice
is stored separately in `%LOCALAPPDATA%\TaskbarFold\usage-consent`.

When enabled, the app sends the package type, version, random installation and session
IDs, sequence number and feature counters to MindSell over HTTPS. It sends a heartbeat
about once per minute while open. It never includes app names, paths, search text or
group contents. Turning reporting off stops transmission, drops queued events and
removes the local installation identifier. The [usage notice](https://taskbarfold.duckapps.ru/en/#privacy)
describes retention. The update check is controlled separately.

## How it works

```
TaskbarFold.exe                 Settings window; the resident sits in the tray
TaskbarFold.Launcher.exe --group <GUID>  Opens a group from a pinned shortcut
TaskbarFold.exe --group <GUID>  Compatible sender for older shortcuts
TaskbarFold.exe --restore-shortcuts  Restores this copy's pins to the main EXE
TaskbarFold.exe --tray          Starts the resident without opening settings
```

The native launcher sends the group ID and cursor position through the per-user
`TaskbarFold.{SID}` pipe. If needed, it starts the adjacent resident with `--tray`.
The resident prepares the requested group first, warms the rest at idle, and
refreshes cached tiles in the background. The opening animation takes 90 ms.

Setup updates existing group shortcuts in place. Starting a portable copy repairs
only shortcuts that point to that copy. If the launcher is missing, run the main
EXE to repair its pins. A renamed main EXE also uses the compatible sender.
To roll back, exit the resident, run `TaskbarFold.exe --restore-shortcuts`, check
that it succeeded, then remove the launcher before restarting the main EXE.

Each group's `AppUserModelID` is `TaskbarFold.Group.{guid}`. Without a distinct value per
group, Windows collapses every pinned group into a single taskbar button, since they all
point at the same executable.

## Building

Requires the .NET 8 SDK on Windows. For the native x64 launcher use PowerShell 7,
Visual Studio C++ tools and the Windows SDK, or pass `-Zig <absolute-path-to-zig.exe>`
to the build script (tested with Zig 0.14.1).

```bash
dotnet test TaskbarFold.sln
```

```bash
dotnet publish src/TaskbarFold.App/TaskbarFold.App.csproj -c Release -o artifacts/publish
```

```powershell
./src/TaskbarFold.Launcher/build.ps1
# Run in a test profile without a running TaskbarFold
./tests/TaskbarFold.Integration/Test-Launcher.ps1
```

Package both EXEs from `artifacts/publish`. A plain .NET build also works without
the native tools, using the compatible sender.

### Layout

```
src/TaskbarFold.Core/     Domain logic and Win32 wrappers — no UI framework
  Models/                 Group, Shortcut, AppSettings, TaskbarLayout
  Services/               GroupRepository, ShortcutResolver, IconCache
  Interop/                ShellLink, IconExtractor, TaskbarInfo, AppxResolver
src/TaskbarFold.App/      WPF: windows, view models, tray, entry point
src/TaskbarFold.Launcher/ Native x64 sender for pinned groups
tests/TaskbarFold.Tests/  xUnit over Core
```

`TaskbarFold.Core` never references WPF and never opens a window. The interop wrappers
return plain models rather than handles, which is what makes the domain layer testable
without a display.

## Update notifications

Once a day the resident fetches a small static file and compares its version with the
running build. If a newer one is published it shows a tray notification; clicking it
opens the download page. **Preferences** in the settings window has the current version,
a **Check now** button that ignores the daily throttle, and a switch to turn the whole
thing off.

The feed is `https://taskbarfold.duckapps.ru/latest.json` — a plain file, not the GitHub
API. The API allows 60 unauthenticated requests an hour per IP, so a single office behind
one NAT would exhaust it and every machine behind that address would quietly stop
checking. A static file is CDN-served and has no such limit, and announcing a release is
one file edit — which also means an announcement can be held back or rolled back without
touching the release itself.

```json
{
  "version": "0.2.0",
  "url": "https://github.com/stavtime/taskbarfold/releases/tag/v0.2.0",
  "notes": "Emoji icons for groups"
}
```

`notes` is optional and appears in the notification. Unknown fields are ignored, so the
format can grow without breaking copies already installed. Only an absolute `https://`
link is ever opened, whatever the feed says. A version that cannot be parsed is treated
as "no update", never as one.

### Publishing a release

The version comes from the git tag. Nothing else needs editing — CI passes it to the
build and to the installer, and fails if the binary it produced disagrees with the tag.
A build carrying the wrong number would report an update to itself for ever.

```bash
git tag v0.2.0 && git push origin v0.2.0
```

After CI creates the GitHub release, verify both downloads and update the
[landing pages and checksums](ops/README.md). Check the live feed separately.
Releases created with the workflow's default token can leave the feed unchanged.

To announce the build, deploy `docs/latest.json` to the feed directory or run
**Publish update feed** with the version and an optional one-line note if SSH secrets
are configured. Verify the version and link at [latest.json](https://taskbarfold.duckapps.ru/latest.json).
To retract an announcement, publish the previous version in the feed.

Required repository secrets:

| Secret | Purpose |
|---|---|
| `DEPLOY_HOST`, `DEPLOY_USER`, `DEPLOY_PATH` | Where to copy `latest.json` |
| `DEPLOY_KEY` | Private key for that account |
| `DEPLOY_PORT` | Optional, defaults to 22 |
| `DEPLOY_KNOWN_HOSTS` | Optional but recommended — pins the host key instead of trusting it on first use |

Set the repository variable `FEED_URL` if the public address ever differs from the
default.

### Managed deployments

Where an organisation rolls out versions itself, telling users about a release they
cannot install is worse than silence. Both values are read from
`HKLM\SOFTWARE\Policies\TaskbarFold`, so setting them takes administrator rights or Group
Policy — which is the point. The same path under `HKCU` is read as a fallback, though
Windows protects the `Policies` hive from ordinary users, so in practice it is HKLM.

| Value | Type | Effect |
|---|---|---|
| `DisableUpdateCheck` | `DWORD` = 1 | No checks at all; the setting is disabled and explained in the UI |
| `UpdateFeedUrl` | `String` | Point at your own feed (absolute HTTPS only) |

Run the new installer to update an existing installation. Setup reuses the install
directory and the current startup setting, keeps `%APPDATA%\TaskbarFold` intact, and
retargets existing group shortcuts when moving from a portable copy. It starts the
installed version in the tray after the update. A fresh interactive installation opens
settings. Setup also writes a `TaskbarFold.installed` marker to distinguish installed
builds from portable ones.

The installer supports unattended deployment:

```bash
TaskbarFold-0.1.0-setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART
```

## Configuration

`%APPDATA%\TaskbarFold\groups.json`, written atomically and versioned. Every save keeps
the outgoing file as `groups.json.bak`, a file that cannot be parsed is set aside as
`groups.corrupt-<timestamp>.json` rather than overwritten, and a file written by a newer
build is left untouched.

```jsonc
{
  "version": 1,
  "settings": { "theme": "System", "iconSize": 48, "showLabels": true },
  "groups": [
    {
      "id": "b3f1…",
      "name": "Work",
      "columns": 5,
      "background": "#1F1F23",
      "opacity": 0.92,
      "shortcuts": [
        {
          "id": "a7c2…",
          "displayName": "Photoshop",
          "target": "C:\\Program Files\\Adobe\\Photoshop.exe",
          "fallbackFileName": "Photoshop.exe"
        }
      ]
    }
  ]
}
```

`fallbackFileName` is what lets a moved application be found again after an update
instead of leaving a dead icon behind.

## License

MIT. See [LICENSE](LICENSE).
