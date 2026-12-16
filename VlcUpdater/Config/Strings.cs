using VlcUpdater.Services;

namespace VlcUpdater;

/// <summary>
/// Every message the app writes at RUNTIME (status lines, dialogs, notes). Reword anything here without touching logic.
/// Static labels (button text, tab names, setting titles) are written directly in the .xaml files.
/// </summary>
public static class Strings
{
    // ---- generic ----
    public const string Cancel = "Cancel";
    public const string Ok = "OK";
    public const string Close = "Close";

    // ---- check flow ----
    public const string OsTooOld = "Windows 11 24H2 required";
    public const string OsTooOldDetail = "This updater is built for Windows 11 24H2 and newer, and won't run on older Windows.";
    public const string Checking = "Checking for updates\u2026";
    public const string CheckingDetail = "Contacting GitHub and artifacts.videolan.org";
    public const string CheckingVlc = "Checking for VLC updates\u2026";
    public static string ChannelDetail(VlcArch a) => $"{a.Label()} nightly channel";
    public const string FirstRun = "You're all set";
    public const string FirstRunDetail = "Noted: your VLC is recorded as the latest nightly.";
    public const string FirstRunQuestion = "Is this the latest nightly?";
    public static string FirstRunQuestionBody(string folder, VlcArch a) =>
        $"This is the first time the updater has seen your VLC, so it doesn't know which nightly you have. " +
        $"The newest {a.Label()} nightly is {folder} ({Format.Pretty(folder)}). " +
        "If you're not sure, choose I don't know and the updater helps you check. Your VLC settings are kept.";
    public const string AnswerYes = "Yes, it's the latest";
    public const string AnswerNo = "No";
    public const string AnswerUnsure = "I don't know";
    public const string DateNotRead = "Type it like Dec 9 2026 04:15.";
    public const string DateNoMatch = "No nightly matches this date. The newest one will be installed.";
    public static string DateMatch(string folder) => $"Matches nightly {folder}.";
    public const string WasPrefix = "was ";
    public const string CloseVlcFirst = "Close VLC, then try again.";
    public const string RebuildingCache = "Rebuilding the VLC plugin cache\u2026";
    public const string CacheRebuilt = "Plugin cache rebuilt";
    public const string NoCacheGen = "vlc-cache-gen.exe wasn't found in Program Files\\VideoLAN\\VLC.";
    public static string CacheGenFailed(int code) => $"vlc-cache-gen exited with code {code}.";
    public const string CloseOtherFirst = "VLC Updater is already open. Close it first, then run it as administrator again.";
    public const string UpToDate = "VLC is up to date";
    public static string UpToDateDetail(VlcArch a) => $"You're on the newest {a.Label()} nightly.";
    public const string UpdateAvailable = "Update available";
    public static string UpdateDetail(string? from, string to) => $"{from ?? "Not installed"}  \u2192  {to}";
    public const string SwitchBuild = "Switch VLC build?";
    public static string SwitchDetail(VlcArch from, VlcArch to, string folder) => $"{from.Label()}  \u2192  {to.Label()}  ({folder})";

    // ---- progress ----
    public const string Reconnecting = "Reconnecting\u2026";
    public const string Preparing = "Preparing\u2026";
    public const string CheckingCache = "Checking the cached installer\u2026";
    public const string Downloading = "Downloading";
    public const string Verifying = "Verifying download\u2026";
    public const string VerifyingDetail = "Checking SHA512";
    public const string ClosingVlc = "Closing VLC\u2026";
    public const string ClosingVlcDetail = "Waiting for it to shut down cleanly.";
    public const string Installing = "Installing\u2026";
    public const string InstallingDetail = "Approve the UAC prompt to continue.";
    public const string Retrying = "Retrying the install\u2026";
    public static string RetryDetail(int code) => $"The installer exited with code {code}. Trying once more.";
    public static string InstallFailed(int code) => $"The VLC installer exited with code {code}.";

    // ---- undo last update ----
    public static string UndoTitle(string back) => $"Go back to {back}?";
    public static string UndoBody(string from, string back, bool offline) =>
        $"This reinstalls {back} over {from}. " +
        (offline ? "The installer is saved on this PC, so it works offline. " : "The installer isn't saved on this PC, so it is downloaded again. ") +
        $"Your VLC settings are kept. {from} is skipped so it isn't installed again right away; a newer nightly, if there is one, is still installed as usual.";
    public const string UndoConfirm = "Go back";
    public const string UndoDone = "Went back";
    public static string UndoDoneDetail(string back, string undone) =>
        $"VLC is on {back} again. {undone} won't be installed again; the next newer nightly will be.";

    // ---- results ----
    public const string Updated = "Updated successfully";
    public static string UpdatedDetail(string folder, VlcArch a, string note) =>
        $"VLC is now on {folder} ({a.Label()}). Your settings were kept.{note}";
    public static string ArchNote(VlcArch actual, VlcArch wanted) =>
        $" (Heads up: the installed vlc.exe is {actual.Label()}, not {wanted.Label()}.)";
    public const string NoVlcAfter = "The installer finished, but vlc.exe wasn't found afterwards.";
    public const string NoExeForBuild = "That build has no .exe installer, and nothing is cached for it.";
    public const string CancelledTitle = "Cancelled";
    public const string CancelledDetail = "Nothing was installed. A partly downloaded file is kept and will resume next time.";
    public const string LeftAsIs = "VLC was left as it is.";
    public const string UpdateCancelled = "Update cancelled";
    public const string VlcStillRunning = "VLC is still running. Close it and press Update now.";
    public const string UacDeclined = "The UAC prompt was declined.";
    public const string Timeout = "The server took too long";
    public const string TimeoutDetail = "Check your connection and press Check again.";
    public const string WentWrong = "Something went wrong";

    // ---- VLC running dialogs ----
    public const string VlcRunningTitle = "VLC is running";
    public const string VlcRunningBody = "VLC has to close before it can be updated. I can close it gently and reopen it when the update is done, or wait until you close it yourself.";
    public const string CloseAndUpdate = "Close VLC and update";
    public const string WaitForClose = "Wait until VLC closes";
    public const string WaitingForVlc = "Waiting for VLC to close\u2026";
    public static string WaitingForVlcDetail(string folder) =>
        $"{folder} is ready. It installs as soon as you close VLC. Keep this window open, or press Cancel.";
    public const string VlcStuckTitle = "VLC isn't closing";
    public const string VlcStuckBody = "It may be busy or showing a prompt. Force it to close? Anything unsaved in VLC will be lost.";
    public const string ForceClose = "Force close";
    public static string SwitchDialogTitle(VlcArch to) => $"Switch VLC to the {to.Label()} build?";
    public static string SwitchDialogBody(VlcArch from, VlcArch to) =>
        $"VLC on this PC is {from.Label()}. This installs the {to.Label()} nightly instead. " +
        "Your VLC settings are kept, but VLC's own installer decides what happens to the old install.";
    public static string InstallArch(VlcArch to) => $"Install {to.Label()}";

    // ---- updating this updater ----
    public const string SelfUpdating = "Updating the updater\u2026";
    public static string SelfUpdateRange(Version to) => $"v{Net.CurrentVersion}  \u2192  v{to}";
    public const string Restarting = "Restarting\u2026";
    public static string RestartingDetail(Version v) => $"Installing v{v}. This window reopens by itself.";
    public static string SelfFailed(string why) => $"Automatic update failed: {why}";
    public static string SelfAvailablePortable(SelfUpdateInfo i) =>
        $"Version {i.Version} is available (you have {Net.CurrentVersion}). This portable copy doesn't update itself: download the new zip.";
    public const string UpdateNow = "Update now";

    // ---- updater update banner ----
    public static string SelfBannerTitle(Version v) => $"Updater {v} is ready";
    public static string SelfBannerPortable(Version v) => $"Updater {v} is available";
    public static string SelfBannerRange(Version v) => $"You have {Net.CurrentVersion}";
    public static string SelfBannerMeta(SelfUpdateInfo i) =>
        Format.Join(i.SizeBytes > 0 ? Format.Bytes(i.SizeBytes) : null,
            i.PublishedAt is { } d ? $"released {Format.Day(d)}" : null,
            "checksum checked");
    public const string SelfBannerNotes = "What's new";
    public const string LaterDismiss = "Later";
    public static string SelfLaterNote(Version v) => $"The updater will remind you about {v} on the next check.";
    public static string RateLimited(DateTimeOffset resetAt) =>
        $"GitHub's rate limit is reached. Try again after {resetAt.ToLocalTime():t}.";

    // ---- "What's new" dialogs ----
    public static string UpdateDialogTitle(Version v) => $"VLC Updater {v} is out";
    public const string UpdateAndRestart = "Update and restart";
    public const string OpenDownloadPage = "Open download page";
    public const string Later = "Later";
    public const string GotIt = "Got it";
    public const string NoNotes = "No release notes were published for this version.";
    public static string JustUpdatedTitle(Version v) => $"Updated to {v}";
    public static string JustUpdatedRange(string from, string to) => $"v{from}  \u2192  v{to}";
    public static string WhatsNewTitle(Version v) => $"What's new in {v}";

    // ---- changes panel / tiles ----
    public const string ChangesNone = "Nothing to compare yet. When a newer nightly is out, the commits since your build show up here.";
    public const string ChangesLoading = "Loading commits\u2026";
    public const string ChangesApprox = "Matched by build time, so it may include a few extra commits or miss one at the edges.";
    public const string ChangesEmpty = "No commits found for this range.";
    public static string ChangesFailed(string why) => $"Couldn't load the commits: {why}";
    public static string CommitCount(int n) => $"{n} commit{(n == 1 ? "" : "s")}";
    public static string CommitsMatching(int shown, int loaded) => $"{shown} of {loaded} commits";
    public const string ChangesNoMatch = "No commits match your filter.";
    public static string ChangesFilterCapped(int loaded, int total) =>
        $"The filter only covers the newest {loaded} of {total} commits. Open GitLab for the rest.";
    public static string ChangesCapped(int shown, int total) => $"Showing the newest {shown} of {total}. Open GitLab for the full list.";
    public const string WhatsNew = "Commits since your build";
    public const string LastUpdate = "What changed in your last update";
    public const string BehindCaption = "commits behind";
    public const string BehindNone = "you're current";
    public const string OtherArea = "Other";
    /// <summary>Heading of an area group on the Changes tab, e.g. "Qt · 12".</summary>
    public static string AreaHeader(string area, int n) =>
        (area.Length == 0 ? OtherArea : char.ToUpperInvariant(area[0]) + area[1..]) + Format.Dot + n;

    // ---- background & self-update notifications ----
    public const string SelfUpdateNotificationTitle = "New VLC Updater available";
    public static string SelfUpdateNotificationBody(Version v) =>
        $"Version {v} is available. Open VLC Updater to install it.";
    public static string BackgroundDownloaded(string folder, VlcArch a) =>
        $"{folder} ({a.Label()}) is downloaded and ready. Open to install.";
    public static string NightlyBody(string folder, VlcArch a) =>
        $"{folder} ({a.Label()}). Open VLC Updater to install it.";
    public const string NightlyTitle = "New VLC nightly available";
    public const string ToastSkip = "Skip this build";
    public const string ToastRemind = "Remind me later";
    public const string BackgroundBothTitle = "VLC and the updater have updates";
    public static string BackgroundBoth(string folder, VlcArch a, Version self) =>
        $"{folder} ({a.Label()}) and updater {self}. Open to install both.";
    public const string SkippedFromToastTitle = "Build skipped";
    public static string SkippedFromToast(string build) => $"{build} was skipped. You'll be told about the next nightly.";
    public const string SnoozedTitle = "Reminder set";
    public static string SnoozedDetail(DateTime until) => $"The next reminder comes after {until:MMM d, HH:mm}.";

    // ---- background check (Settings card + the headless run) ----
    public const string BackgroundActivity = "Background check";
    public const string BackgroundInstalledOnly = "Only available in the installed copy of the updater.";
    public const string BackgroundOff = "Off: nothing runs in the background.";
    public const string BackgroundNeverRan = "Hasn't run yet.";
    public const string BackgroundChecking = "Running a background check\u2026";
    public const string BackgroundCheckDone = "Background check done";
    public static string BackgroundEvery(int hours) => hours == 24 ? "Once a day" : hours == 1 ? "Every hour" : $"Every {hours} hours";
    public static string BackgroundLastRun(DateTime when, string? result) =>
        $"Last check {Format.When(when)}{(string.IsNullOrWhiteSpace(result) ? "" : Format.Dot + result)}";
    public static string BackgroundUpToDate(string folder) => $"up to date ({folder})";
    public static string BackgroundNewNightly(string folder, bool downloaded) =>
        downloaded ? $"{folder} downloaded and ready" : $"new nightly {folder}";
    public static string BackgroundUpdaterOnly(Version v) => $"updater {v} available";
    public static string BackgroundBothReady(string folder, Version v) => $"{folder} and updater {v} available";
    public const string BackgroundNoVlc = "VLC not found, so there is nothing to compare";
    public static string BackgroundPaused(DateTime until) => $"paused until {until:MMM d, HH:mm}";
    public static string BackgroundFailed(string why) => $"couldn't check: {why}";
    public static string BackgroundTaskFailed(string why) => $"Couldn't set up background checks: {why}";

    // ---- tabs: settings / builds ----
    public const string BackgroundOnFailed = "Couldn't turn on background checks";
    public const string BackgroundOffFailed = "Couldn't turn off background checks";
    public const string CachedMark = "cached";
    public const string NoCache = "No cached installers";
    public static string CacheInfo(int n, long bytes) =>
        $"{n} cached installer{(n == 1 ? "" : "s")}{Format.Dot}{Format.Bytes(bytes)} (for offline rollback)";
    public static string LastChecked(DateTime t) => $"Last checked {t:t}";
    public static string CacheKeepChoice(int n) => $"Keep the last {n}";

    // ---- 5.2.1 comforts ----
    public const string Copied = "Copied";
    public static string AutoCheckChoice(int hours) => hours == 1 ? "Every hour" : hours == 24 ? "Once a day" : $"Every {hours} hours";
    public const string ResetTitle = "Reset settings?";
    public const string ResetBody = "Every option goes back to its default. Your installed VLC, the build history and the saved installers are not touched, and background notifications stay as they are.";
    public const string ResetConfirm = "Reset";
    public const string ResetDone = "Settings reset";
    public const string ResetDoneDetail = "Everything is back to its default.";
    public const string CopyList = "Copy list";
    public const string CopyId = "Copy commit ID";
    public const string CopyTitle = "Copy title";
    public const string CopyLink = "Copy link";
    public const string NoSkipped = "No build is skipped.";
    public static string SkippedRow(string folder) => $"Skipped: {folder}";
    public const string SkipCleared = "Skip cleared";
    public static string SkipClearedDetail(string folder) => $"{folder} can be offered again.";

    // ---- activity log / pause ----
    public const string ActivityNone = "Nothing yet. Checks, installs and problems are listed here.";
    public static string ActivityLine(ActivityEntry e) => Format.Join(Format.Stamp(e.When), e.Title, e.Detail);
    public const string PausedTitle = "Updates paused";
    public static string PausedDetail(string folder, DateTime until) =>
        $"{folder} is ready. Automatic installs are paused until {until:MMM d, HH:mm}. Press Update now to install it.";
    public static string PausedUntil(DateTime until) => $"Paused until {until:MMM d, HH:mm}. Update now still installs.";
    public const string PauseOff = "Not paused";
    public static string PauseChoice(int days) => days == 1 ? "1 day" : $"{days} days";
    public const string PauseOffHint = "Holds automatic installs for the time you pick. Update now still installs.";
    public const string CheckAgain = "Check again";
    public const string CopyBuildName = "Copy build name";
    public const string ArchAuto = "Auto (match the installed VLC)";

    // ---- installed vs portable ----
    public const string PortableNote = "Portable copy: settings and cached installers live in the Data folder next to the app. It never installs itself over anything.";
    public const string InstalledNote = "Installed copy.";

    // ---- skip a build / history ----
    public const string SkippedTitle = "Build skipped";
    public static string SkippedDetail(string folder) =>
        $"{folder} was skipped. You'll get the next nightly. You can still install it from the Builds tab.";
    public const string HistoryNone = "No installs yet. Updates you make here are listed with their dates.";
    public static string HistoryLine(HistoryEntry e) =>
        Format.Join(Format.Stamp(e.When), $"{e.From ?? "\u2014"}  \u2192  {e.To}", e.Arch);
}
