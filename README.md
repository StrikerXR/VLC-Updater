# VLC Updater

A small, dark Windows app that keeps **VLC's nightly build** up to date.

Open it and it checks VideoLAN's nightly channel. If there is a newer build than the one it last recorded, it downloads
the installer, verifies its SHA-512 and installs it silently over your existing VLC. Your VLC settings in
`%APPDATA%\vlc` are never touched.

**Requires:** Windows 11 24H2 (build 26100) or newer, 64-bit. ARM64 support exists in the code but is only built on request.

## Install

1. Download `VlcUpdater-Setup-<version>-x64.exe` from the [latest release](https://github.com/strikrx/VLC-Updater/releases/latest).
2. Run it. No administrator rights needed; it installs per user.
3. Already have the updater? It offers new versions of itself, so you only do this once.

Silent install: `VlcUpdater-Setup-X.Y.Z-x64.exe /VERYSILENT` (add `/relaunch=1` to reopen the app afterwards).

## What it does

- **Checks and installs on open.** Downloads while VLC keeps running and closes VLC only right before installing,
  or waits for you to close it. Prefer control? Turn automatic installs off and you get an *Update now* button.
- **Tough downloads.** Resumes after a dropped connection or a stall, retries with backoff, shows speed and time left.
- **Changes tab.** The VLC commits between your build and the newest, grouped by area, with a filter. A *Behind* tile counts them.
- **Builds tab.** Install any of the 15 newest builds, undo the last update (works offline from the cache), skip a broken
  nightly, and see recent installs and activity. The cache keeps 2, 3, 5 or 10 installers; the current and previous build are never removed.
- **First run.** Asks *Is this the latest nightly?* and shows where VLC keeps its build date if you don't know.
- **Changed digits.** Build numbers show red for what goes and green for what comes in.
- **Comfort settings.** Pause automatic installs for 1, 7 or 30 days, keep the window on top, set the check interval,
  pick an accent color, or reset everything.
- **Administrator tools** (start the app with *Run as administrator*): rebuild VLC's plugin cache and remove its desktop shortcut after updates.
- **Self-update** from this repo's GitHub Releases (see below).
- **Seasonal touch.** Light snow from December 15 to January 1.

State lives in `%LOCALAPPDATA%\VlcUpdater\state.json`; cached installers are in `%LOCALAPPDATA%\VlcUpdater\cache\x64`.

## Self-update

On open, the installed copy asks GitHub for the latest release. If it is newer, the updater downloads the setup for its own CPU type,
checks it against the release's `SHA256SUMS.txt` (no checksum, no install), runs it silently and reopens itself.

- A failed self-update never blocks the VLC update.
- Turn it off in Settings and you get an *Update and restart* banner instead. *Later* means "not this version again".
- A verified setup is kept for a few days, so a second attempt needs no download.
- A build-folder or debugger run never replaces the installed app.
- *Include pre-releases* takes whichever version is newest.

## Background checks (optional, off by default)

Settings > *Check for new nightlies in the background* (installed copy only) creates one per-user scheduled task,
`VlcUpdater Background Check`, with no admin rights. It runs `VlcUpdater.exe --background-check` at sign-in and every 1, 3, 6, 12 or 24 hours.

- A run has no window: it looks for a newer nightly (and updater), shows **one** notification if there is one, and exits. It never installs anything.
- Notifications have *Update now*, *Skip this build* and *Remind me later* buttons.
- It stays quiet from 23:00 to 07:00, while installs are paused, and for skipped builds.
- Turning it off, or uninstalling, removes the task and its two small per-user registry keys.

## Where builds come from

64-bit VLC nightlies come from `https://artifacts.videolan.org/vlc/nightly-win64/`, with `nightly-win64-llvm/` as a fallback.
The channel list is in `VlcUpdater/Config/AppConfig.cs`.

## Uninstall

Windows Settings > Apps > VLC Updater. This removes everything the updater created: saved settings, the cache in
`%LOCALAPPDATA%\VlcUpdater`, the background task and its registry keys. VLC itself and your VLC settings are never touched.

## Portable mode

Put a `portable.flag` file next to `VlcUpdater.exe` and all data is kept in a `Data` folder beside it. A portable copy never installs itself
and never schedules anything. The release workflow no longer builds a portable zip.

---

## For developers

Start with [AGENTS.md](AGENTS.md) (people and AI agents alike). It has the ground rules, a "change X, edit file Y" map and the design language.

### Stack

| Piece | What |
|---|---|
| Runtime | .NET 11, C# 15 |
| UI | WinUI 3 via Windows App SDK 2.x, unpackaged and self-contained (no MSIX, no runtime install) |
| Packages | Central package management: all versions in [`Directory.Packages.props`](Directory.Packages.props) |
| Shared build settings | [`Directory.Build.props`](Directory.Build.props) (C# version, nullable, NuGet audit) and [`.editorconfig`](.editorconfig) |
| Installer | Inno Setup 7.2 (preview; first release with the light/dark wizard we use) |
| CI | GitHub Actions, run by hand |
| Dependency updates | Dependabot ([`.github/dependabot.yml`](.github/dependabot.yml)) |

Build locally (Windows only, needs the Windows SDK):

```powershell
python -m pip install pillow numpy   # one-time, for the icon script
python tools/make_icons.py
dotnet build VlcUpdater -c Release -p:Platform=x64
```

### Dependencies

Dependabot checks NuGet and GitHub Actions weekly. The Windows App SDK and the Windows SDK Build Tools arrive together in one
grouped pull request, major and minor bumps included, so upgrading is a review-and-merge job. Security fixes skip the schedule.
New releases wait three days before being proposed.

Not covered by Dependabot: the Inno Setup version (`INNO_VERSION` and `INNO_TAG` in `.github/workflows/build.yml`) and the .NET SDK
(`setup-dotnet` takes `11.x`). Workflow actions track `@main` on purpose.

### Versioning and releases

`VERSION` holds the one version used for the app, the setup name (`VlcUpdater-Setup-27.0.0-x64.exe`), the git tag (`v27.0.0`) and the
GitHub Release. The major number follows the year. To ship:

1. Edit `VERSION`.
2. Overwrite `CHANGELOG.md` with that version's notes. The first line must be `# What's new in X.Y.Z`.
3. Run **Actions > Build & Release > Run workflow**.

Details:

- The default is **Publish a release**, x64 only. Other choices: pre-release, drafts, and *Test build* (publishes nothing).
  Tick *ARM64* only if you need that installer.
- Checks along the way: `VERSION` must look like `1.2.3` and not be older than the latest release, the `CHANGELOG.md` heading must match,
  the published exe's CPU type must match, the x64 installer is smoke-tested (install, reinstall, uninstall), and after publishing
  the release is downloaded and checked against `SHA256SUMS.txt`.
- Re-running the same version just replaces that release's files.
- If a publish ever fails inside "crossgen", delete the `PublishReadyToRun` line in the csproj (it only speeds up start-up).

### Installer

Dark or light to match Windows, per-user (no admin), Windows 11 24H2 or newer. A newer setup over an older install says *update* and keeps your settings.
The `AppId` GUID and the notification AUMID must never change, or older installs stop being recognized.
