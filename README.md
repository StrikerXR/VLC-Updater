# VLC Updater

A small WinUI 3 app for **Windows 11 24H2 or newer** (64-bit) that keeps VLC's nightly build current. Open it and it checks VideoLAN's
nightly channel; if there is a newer build than the one it last recorded, it downloads the `.exe`, verifies its SHA512 and
installs it silently over your existing VLC. `%APPDATA%\vlc` is never touched.

This is a personal tool for one or two PCs. Nothing runs in the background unless you turn on the one optional exception
(see "Background update checks").

For anyone changing the code (people or AI agents): start with [AGENTS.md](AGENTS.md). It has the rules, a "change X, edit
file Y" map and the design language.

## What it does
- **Checks and installs** the newest nightly on open (or shows an *Update now* button if you turn automatic installs off).
  Installs are downloaded while VLC keeps running; VLC is closed only right before installing, or the updater waits for you
  to close it.
- **Resilient downloads:** resumes after a dropped connection or a stall, retries with backoff, shows speed and time left.
- **Changes tab:** the VLC commits between your build and the newest, grouped by area, with a filter. A *Behind* tile counts them.
- **Builds tab:** install any of the 15 newest builds, undo the last update (works offline from the cache), skip a broken
  nightly, and see recent installs and activity. 2, 3, 5 or 10 installers are cached; the current and previous build are never removed.
- **First run:** asks *Is this the latest nightly?* and shows where VLC keeps its build date if you don't know.
- **Changed digits:** build numbers show red for what goes and green for what comes in. Settings can turn it off.
- **Pause automatic installs** for 1, 7 or 30 days. **Keep on top**, check interval, accent color, and a *Reset settings* link.
- **Administrator tools** (start with *Run as administrator*): rebuild VLC's plugin cache, remove its desktop shortcut after updates.
- **Self-update** from this repo's GitHub Releases (see below).
- **Santa hat** icon in December.

The window is flat OLED black and the app is always dark. State is in `%LOCALAPPDATA%\VlcUpdater\state.json`;
cached installers are in `...\cache\x64`.

## Self-update
On open, the installed copy asks GitHub for the latest release. If it is newer, the updater downloads the setup for its own
CPU type, checks it against the release's `SHA256SUMS.txt` (no checksum, no install), runs it silently and reopens itself.
A failed self-update never blocks the VLC update. Turn it off in Settings and you get an *Update and restart* banner instead.
*Later* means "not this version again"; a verified setup is kept for a few days so a second attempt needs no download.
A build-folder or debugger run never replaces the installed app. *Include pre-releases* takes whichever version is newest.

## Background update checks (optional, off by default)
Settings > *Check for new nightlies in the background* (installed copy only). It creates one per-user scheduled task
(`VlcUpdater Background Check`, no admin) that runs `VlcUpdater.exe --background-check` at sign-in and every
1, 3, 6, 12 or 24 hours. A run has no window: it looks for a newer nightly (and updater), shows one Windows notification
if there is one, and exits. It never installs anything. Notifications have *Update now*, *Skip this build* and *Remind me
later* buttons, and stay quiet from 23:00 to 07:00, while installs are paused, and for skipped builds. Turning it off or
uninstalling removes the task and the two small per-user registry keys it uses.

## Architecture
64-bit VLC comes from `https://artifacts.videolan.org/vlc/nightly-win64/` (with `nightly-win64-llvm/` as a fallback). The channel
list is in `Config/AppConfig.cs`. ARM64 support still exists in the code but nothing builds it unless you ask (see below).

## Versioning and releases
`VERSION` holds the one version used for the app, the setup name (`VlcUpdater-Setup-8.1.0-x64.exe`), the git tag
(`v8.1.0`) and the GitHub Release. To ship: edit `VERSION`, overwrite `CHANGELOG.md` with that version's notes (first line
`# What's new in X.Y.Z`), then run **Actions > Build & Release > Run workflow**. Nothing else needs touching:

- The default is **Publish a release**, x64 only. No confirmation box. Other choices: pre-release, drafts, and
  *Test build* (publishes nothing). Tick *ARM64* only if you ever need that installer.
- Checks along the way: `VERSION` must look like `1.2.3` and not be older than the latest release; the `CHANGELOG.md` heading
  must match; the published exe's CPU type must match; the x64 installer is smoke-tested (install, reinstall, uninstall);
  after publishing, the release is downloaded and checked against `SHA256SUMS.txt`.
- Re-running the same version just replaces that release's files.
- The actions are pinned to major versions and Dependabot keeps them and the NuGet packages current (Windows App SDK
  major and minor bumps stay manual).
- If a publish ever fails inside "crossgen", delete the `PublishReadyToRun` line in the csproj (it only speeds up start-up).

## Installer
Dark, per-user (no admin), Windows 11 24H2 or newer. A newer setup over an older install says *update* and keeps your settings.
**Uninstalling removes everything**, including the saved settings, cache in
`%LOCALAPPDATA%\VlcUpdater`, the background task and the registry keys. Your VLC settings and VLC itself are never touched.
Silent mode: `VlcUpdater-Setup-X.Y.Z-x64.exe /VERYSILENT` (add `/relaunch=1` to reopen the app afterwards, which is what self-update does).

Portable mode still exists in the code: a `portable.flag` file next to the exe keeps all data in a `Data` folder beside it and
never installs itself or schedules anything. The workflow no longer builds a portable zip.

## Keyboard shortcuts
| Keys | Does |
|------|------|
| F5 or Ctrl+R | Check again |
| Ctrl+1 / 2 / 3 | Changes / Settings / Builds tab |
| Ctrl+, | Settings tab |
| Ctrl+F | Filter the commits |
| Ctrl+L | Launch VLC |

Click a build tile to copy its name. Right-click a commit to copy its ID, title or link.
