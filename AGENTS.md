# AGENTS.md — start here

WinUI 3 app (.NET 11, Windows App SDK 2.x, Windows 11 24H2 (build 26100) or newer, x64; ARM64 only when asked for) that keeps VLC's nightly build current.
Personal tool for 1-2 PCs: keep it small, stable and quiet. Fixing and polishing beats adding features nobody asked for.
Repo and releases: https://github.com/strikrx/VLC-Updater (`AppConfig.Repo`).
This file is a guide, not a contract. Open the file you need (see the map) instead of reading the whole repo.

## 1. Ground rules
Use judgment. Everything below is a default; break one when the task clearly needs it and mention it in your summary.
* **Safety first, the rest is flexible.** The few rules that protect users or the release are marked **(keep)**. Everything else is a preference.
* **(keep) Launch links are untrusted input.** Anything can open `vlcupdater:...`. `LaunchIntent` accepts only known actions and a build
  name like `yyyyMMdd-HHmm`; a link should never do more than the app would do when opened normally.
* **(keep) Undo needs the previous installer.** Keep `AppConfig.CacheKeepChoices` at 2 or more and let `PruneCache` protect the current and previous build.
* **(keep) Installer sync:** names in `Config/AppConfig.cs` marked "keep in sync with installer.iss" (task name, AUMID, uninstall key) must match `installer/installer.iss`.
  The `AppId` GUID and the AUMID never change, or old installs and notifications break.
* **(keep) VLC settings:** don't touch `%APPDATA%\vlc` from code.
* **Dependencies:** versions live in `Directory.Packages.props` (central package management). When you add or touch a package, look up the real
  latest stable version instead of guessing; leave things that are already unpinned (workflow `@main` actions, pip packages) unpinned.
  Dependabot handles routine bumps. Upgrading the Windows App SDK is fine when asked or needed; Dependabot groups it with the Windows SDK build tools.
* **Version:** the single source is `VERSION` (`MAJOR.MINOR`, plus `.PATCH` only when not 0, never `.0.0`; the major number follows the year: 27.x). Bump it when asked or when shipping.
* **CHANGELOG.md:** holds the notes of the version in `VERSION` only, in short plain English. Update it when users would notice a change.
  First line `# What's new in X.Y.Z`, then `## New`, `## Improved`, `## Fixed` (skip empty ones). It feeds the in-app "What's new" dialog
  and the top of the GitHub release, and CI checks the first line.
* **Workflows:** edit `.github/workflows/` freely when the task touches CI, the release or the build inputs. Otherwise leave them alone.
* **Removing a feature:** remove all of it (code, strings, config, docs, changelog). Leftovers are what break CI.

## 2. Where to change things (the map)
| I want to…                                   | Edit only this                              |
|----------------------------------------------|---------------------------------------------|
| Change a URL, size, count, timeout, task name | `VlcUpdater/Config/AppConfig.cs`    |
| Reword a status line, dialog or note          | `Config/Strings.cs`                         |
| Change a color, radius or opacity             | `Theme/Tokens.xaml`                         |
| Change a shared look (card, label, mono)      | `Theme/Styles.xaml`                         |
| Change a glyph used in code                   | `Config/Icons.cs`                           |
| Change how dates/sizes/times display          | `Config/Format.cs`                          |
| Add or change a setting                       | `Services/App/AppState.cs` + `Views/SettingsPanel.xaml(.cs)` |
| Change the status card                        | `Views/StatusCard.xaml(.cs)`                |
| Change the 3 tiles                            | `Views/BuildTiles.xaml(.cs)`, `Views/Tile.xaml(.cs)` |
| Change the commits list                       | `Views/ChangesPanel.xaml(.cs)` + `Window/MainWindow.Changes.cs`; area grouping in `Services/Updates/CommitGroups.cs` |
| Change the Builds tab (rollback, cache)       | `Views/BuildsPanel.xaml(.cs)`               |
| Change bottom buttons                         | `Views/ActionBar.xaml(.cs)`                 |
| Add a tab                                     | `MainWindow.xaml` (SelectorBarItem + panel) + one line in `Tabs_SelectionChanged` |
| Change the check / install / self-update flow | `Window/MainWindow.Check.cs` / `.Install.cs` / `.SelfUpdate.cs` |
| Change window look, size, icon choice         | `Window/MainWindow.Chrome.cs`                      |
| Change VLC channel discovery / download       | `Services/Updates/UpdateService.cs`, `Services/Updates/Downloader.cs`|
| Change updater self-update (incl. pre-releases) | `Services/Updates/SelfUpdater.cs`                 |
| Change the "updater is ready" banner          | `Views/UpdateBanner.xaml(.cs)`, `Window/MainWindow.SelfUpdate.cs` |
| Change the background notification            | `Services/Background/BackgroundRun.cs` (what it says), `Services/Background/Toast.cs` (toast XML) |
| Change the background schedule / task         | `Services/Background/ScheduledTask.cs`, `AppConfig.Background*` |
| Change a NuGet version or add a package       | `Directory.Packages.props` (versions) + `VlcUpdater/VlcUpdater.csproj` (references) |
| Change dependency update rules                | `.github/dependabot.yml`                    |
| Change shared build settings (C# version, nullable, audit) | `Directory.Build.props`, `.editorconfig` |
| Redraw the app icon                           | `tools/make_icons.py`, then run it          |
| Reword the release notes / what's new dialog  | `CHANGELOG.md` (text), `Views/WhatsNewDialog.xaml(.cs)`, `Views/ChangelogRenderer.cs` (Markdown subset) |
| Change when the what's new dialogs appear     | `Window/MainWindow.WhatsNew.cs`, `Window/MainWindow.SelfUpdate.cs` |
| Change portable behaviour                     | `Services/App/Portable.cs` (marker file, data folder); CI "Package portable zip" step |
| Change skip-build / install history           | `Window/MainWindow.Check.cs`, `Window/MainWindow.Install.cs`, `Views/ActionBar.xaml(.cs)`, `Views/BuildsPanel.xaml(.cs)` |
| Change "Undo last update"                     | `Window/MainWindow.Undo.cs`, `Views/ActionBar.xaml(.cs)` (needs `PreviousBuild/Hash/Arch` in `AppState`) |
| Change "wait for VLC to close" / the VLC-running dialog | `Window/MainWindow.Vlc.cs`; poll/grace times in `Config/AppConfig.cs` |
| Change the first-run "Is this the latest?" question | `Window/MainWindow.FirstRun.cs`, `Window/MainWindow.Check.cs`; date help in `Views/BuildDateDialog.xaml(.cs)`, `Config/BuildDate.cs` |
| Change the red/green changed digits            | `Window/MainWindow.Ui.cs`, `Config/BuildDiff.cs`, `Views/BuildTiles.xaml.cs` |
| Change administrator-only tools                | `Services/Vlc/AdminTools.cs`, `Services/App/Elevation.cs`, `Views/AdminCard.xaml(.cs)`, `Window/MainWindow.Admin.cs` |
| Show a dialog                                  | always through `ShowDialogAsync` (`Window/MainWindow.Ui.cs`) |
| Change notification buttons / launch links    | `Services/Background/BackgroundRun.cs` (buttons), `Services/Background/LaunchIntent.cs` (links), `App.xaml.cs`, `Window/MainWindow.xaml.cs` |
| Change the Changes filter                     | `Services/Updates/CommitFilter.cs` (rules), `Views/ChangesPanel.xaml(.cs)` |
| Change the activity log (Builds tab list)     | `Services/App/ActivityLog.cs` (file + list), `Window/MainWindow.Ui.cs` (what gets logged), `Views/StatusCard.xaml.cs` (`Settled` event), `Views/BuildsPanel.xaml(.cs)` |
| Change "Pause automatic installs"             | `Services/App/AppState.cs` (`AutoUpdatePausedUntil`), `Window/MainWindow.Check.cs`, `Views/SettingsPanel.xaml(.cs)`, `Window/MainWindow.Comfort.cs` (reset); choices in `AppConfig.PauseChoiceDays` |
| Change the background check's etiquette (quiet hours, snooze, one toast) | `Services/Background/BackgroundCheck.cs` (quiet/snooze), `Services/Background/BackgroundRun.cs` (`Announce`), `AppConfig.Background*` |
| Change keep-on-top, check interval, reset settings, stop skipping | `Window/MainWindow.Comfort.cs`, `Views/SettingsPanel.xaml(.cs)`, `Views/BuildsPanel.xaml(.cs)` |
| Change how many installers are cached         | `AppConfig.CacheKeepChoices`, `Views/SettingsPanel.xaml(.cs)`, `Window/MainWindow.Install.cs` (`PruneCache`) |

## 3. Structure (guidelines, keep it cheap for the next agent)
* **Small files.** Under ~150 lines is nice; consider splitting past ~250 (partial class for `MainWindow`, new `UserControl` for UI). One topic per file.
* **Views stay simple.** A view exposes a few public methods/events (`Set…`, `Show…`, `…Clicked`) and doesn't reach into another view's controls. `MainWindow` connects views.
* **Keep logic out of XAML code-behind.** Network, files, registry and processes belong in `Services/`.
* **Avoid magic values inline.** URLs and numbers go to `AppConfig`, runtime messages to `Strings`, colors to `Tokens.xaml`. Static labels (button text, tab names, setting titles) stay in the `.xaml` next to the control.
* **Services have no UI.** They take a `CancellationToken` and `IProgress<T>` and never show dialogs.
* **File headers** (`///` or `<!-- -->`) are welcome on non-trivial files; keep them true when you edit.
* **Settings:** add a property with a default to `AppState` so old state.json files keep working. Prefer fewer settings.
* **Errors:** user-facing failures normally go through `Status.Set(..., Phase.Bad)` via `RunGuardedAsync`.
* **Modern C#:** the project builds with C# 15 (`LangVersion` latest). File-scoped namespaces, collection expressions, primary constructors, `[GeneratedRegex]` and
  `[LibraryImport]`-style source generators are all welcome in code you are touching anyway. No need for drive-by rewrites.
* `ImplicitUsings` and `Nullable` are on (in `Directory.Build.props`). Warnings are not errors, but try not to add new ones.

## 3b. Verify
* Build: `dotnet build VlcUpdater -c Release -p:Platform=x64` (needs the Windows SDK; Windows only).
* If you cannot build, say so rather than claiming it compiles. Check that XAML is well-formed and every `x:Name`, handler and member you call exists. Search for leftovers of anything you removed.
* Smoke test by eye: opens, checks, tiles fill, all 3 tabs switch, Settings toggles persist across restart.
* Portable: create `portable.flag` next to the exe; state must then appear in `Data\`, and no scheduled task may be created.
* What's new: with an older `LastSeenVersion` in state.json the post-update dialog shows once; "What's new in this version" in Settings always opens it.

## 4. Design language (the look to aim for)
**Feel:** calm, dark-friendly Windows 11 utility. Native controls, one warm accent, generous space, no decoration that doesn't carry information.

**Color** (all in `Theme/Tokens.xaml`; avoid hard-coding)
* Brand orange `#FF8800` = the only accent: progress bar, working/download icon, title badge, primary button (system accent button).
* Phases: working/download = orange, good = green `#6CCB5F`, warn = yellow `#FCE100`, bad = red `#FF6B6B`. The badge behind the icon uses the same color at 20% (`…TintBrush`).
* The window is flat OLED black (`VnuWindowBackgroundBrush`, set on the root grid) and the app is always dark (`RequestedTheme="Dark"` in `App.xaml`). No Mica: it switches between two blacks when focus changes. Cards and controls take their fills from Windows theme resources (`CardBackgroundFillColorDefaultBrush`, etc.).

**Shape & space**
* Cards: `VnuCard` (radius 12, 1px card stroke, padding 16; status card 20; tiles 16,12).
* Page padding 24 sides / 20 bottom; 12 between blocks; 8 between buttons; 10–14 inside cards.
* Window 680×800 DIP, resizable, not maximizable; never taller than the screen.

**Type**
* Headline: `SubtitleTextBlockStyle`. Body: default. Meta/hints: `VnuLabel` (12px, 60% opacity). Build numbers: `VnuMono` (Consolas 16).
* Section labels in tiles are UPPERCASE `VnuLabel`; everything else is sentence case. Use `…` (not `...`) and `→` for "from → to". Join meta with ` · ` (`Format.Join`).

**Layout**
* Top to bottom: banner (only when needed) → status card → tiles → tabs (Changes · Settings · Builds) → active panel (fills space, scrolls inside) → action bar.
* One primary (accent) button on screen: "Check again" / "Update now". Secondary buttons are default style. Icon buttons carry a tooltip.
* Settings are plain toggles with a short title; add a one-line hint only when the consequence isn't obvious. Hide controls that don't apply (e.g. build picker on x64 PCs).

**Voice**
* Short, calm, plain English. Say what happened and what to do next. No exclamation marks, no jargon, no blame. Errors show the real reason in the detail line.

**Motion:** built-in control transitions plus one staggered entrance on the main blocks when the window opens. Nothing loops or bounces. Progress is a bar plus a text line (`12 MB of 40 MB · 6 MB/s · 8s left`).

**Depth (6.1):** the status card is a hero card (`VnuHero`, radius 16) with a soft diagonal wash in the phase color
(built in `StatusCard.xaml.cs` from the phase brush, so it follows the accent) and the download percentage on the bar
row. The updater banner (`Views/UpdateBanner.xaml`) is a card too, not an info bar, and the
accent picker is a row of swatches. Tiles and settings rows carry a small tinted icon chip (`VnuIconChip`). Settings are
grouped under `VnuSectionTitle` headings with `VnuDivider` between rows. The window is flat OLED black.

**Icons:** Segoe Fluent Icons glyphs only (`FontIcon`), 14px in buttons, 24px in the status badge. The app icon is generated by `tools/make_icons.py`: a flat Fluent-style orange squircle (soft gradient, no glossy rim, very light shadow), white rounded arrow into a tray, small crescent moon ("nightly") at ≥64px; December swaps in a Santa-hat variant. The script also writes `Assets/app-logo.png` (title bar and dialogs). Keep file names `app.ico` / `app-christmas.ico` / `app-logo.png` (CI, installer and the app reference them).

**Accessibility:** keep every interactive control reachable by keyboard with visible text or a tooltip, and don't convey state by color alone (the status icon glyph changes with the phase too).
