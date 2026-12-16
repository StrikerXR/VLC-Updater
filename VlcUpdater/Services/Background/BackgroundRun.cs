namespace VlcUpdater.Services;

/// <summary>What one headless run found. <paramref name="Summary"/> is the short line shown in Settings and the activity log.</summary>
public sealed record BackgroundResult(bool Newer, string? Folder, bool PreDownloaded, string Summary);

/// <summary>
/// The headless run behind the optional background check: what the scheduled task starts with --background-check,
/// and what Settings' "Run a check now" calls with notify: false. It lives apart from Services/BackgroundCheck.cs
/// (the switch) and Services/Toast.cs (the notification) so each file stays one topic.
///
/// Order: the updater first, then the VLC nightly. Never installs anything — at most it pre-downloads a verified
/// installer so pressing "Update now" is instant — then shows at most one toast, records one activity line, exits.
/// Add something to the run here; change what the toast says in Strings.cs.
/// </summary>
public static class BackgroundRun
{
    private const string Protocol = AppConfig.Protocol;

    /// <summary>
    /// Runs one check. <paramref name="notify"/> is false for the on-demand run in Settings (no toast, still logged).
    /// </summary>
    public static async Task<BackgroundResult> RunAsync(bool notify, CancellationToken ct)
    {
        var state = StateStore.Load();
        if (!state.BackgroundCheck)
        {
            BackgroundCheck.Disable();
            return new BackgroundResult(false, null, false, Strings.BackgroundOff);
        }

        BackgroundResult result;
        try
        {
            result = await CheckAsync(state, notify, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // gave up: no activity line, Windows tries again later
        }
        catch (Exception ex)
        {
            result = new BackgroundResult(false, null, false, Strings.BackgroundFailed(ex.Message));
        }

        Record(result, notify);
        return result;
    }

    /// <summary>A background run can't install the updater (UAC with no window), but it can have it ready.</summary>
    private static async Task<SelfUpdateInfo?> CheckSelfAsync(AppState state, CancellationToken ct)
    {
        try
        {
            var self = await SelfUpdater.CheckAsync(state.AllowPreRelease, ct).ConfigureAwait(false);
            if (self is not null && state.AutoUpdateSelf && !state.IsAutoUpdatePaused())
                await SelfUpdater.PrefetchAsync(self, ct).ConfigureAwait(false);
            return self;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return null; } // GitHub unreachable or rate-limited: the VLC check still counts
    }

    private static async Task<BackgroundResult> UpdaterOnlyAsync(Task<SelfUpdateInfo?> selfTask)
    {
        var self = await selfTask.ConfigureAwait(false);
        return new BackgroundResult(self is not null, null, false,
            self is null ? Strings.BackgroundNoVlc : Strings.BackgroundUpdaterOnly(self.Version));
    }

    private static async Task<BackgroundResult> CheckAsync(AppState state, bool notify, CancellationToken ct)
    {
        // 1) This updater, running alongside the VLC check so a short background run finishes sooner.
        var selfTask = CheckSelfAsync(state, ct);

        // 2) The VLC nightly for the CPU type we manage.
        var vlc = VlcLocator.Find();
        if (vlc is null || state.InstalledBuild is null) return await UpdaterOnlyAsync(selfTask).ConfigureAwait(false);

        var target = ArchInfo.ParseKey(state.ArchOverride) ?? vlc.Arch ?? ArchInfo.Native;
        if (!ArchInfo.Supported.Contains(target)) target = ArchInfo.Native;
        if (vlc.Arch is { } have && have != target) return await UpdaterOnlyAsync(selfTask).ConfigureAwait(false);

        var svc = new UpdateService { Arch = target };
        var folders = await svc.ListFoldersAsync(ct).ConfigureAwait(false);
        var latest = await svc.GetLatestAsync(folders, ct).ConfigureAwait(false);
        var self = await selfTask.ConfigureAwait(false);

        if (string.CompareOrdinal(state.InstalledBuild, latest.Folder) >= 0)
            return new BackgroundResult(self is not null, null, false, Strings.BackgroundUpToDate(latest.Folder));

        // A newer nightly exists. With automatic installs on (and not paused) fetch it now, so "Update now" is
        // instant. Never a skipped build, and never anything else.
        var preCached = false;
        if (state.AutoUpdate && !state.IsAutoUpdatePaused() && state.SkippedBuild != latest.Folder)
        {
            try
            {
                await svc.EnsureInstallerAsync(latest, new Progress<DownloadProgress>(),
                    new Progress<InstallStage>(), ct).ConfigureAwait(false);
                preCached = true;
            }
            catch { /* best-effort pre-download */ }
        }

        if (notify) Announce(latest, target, self, preCached);

        var summary = state.IsAutoUpdatePaused() && state.AutoUpdatePausedUntil is { } pausedUntil
            ? Strings.BackgroundPaused(pausedUntil)
            : self is not null
                ? Strings.BackgroundBothReady(latest.Folder, self.Version)
                : Strings.BackgroundNewNightly(latest.Folder, preCached);
        return new BackgroundResult(true, latest.Folder, preCached, summary);
    }

    /// <summary>
    /// Shows at most one toast for the newest news, and only records it when Windows really showed it. Honours quiet
    /// hours, a pending reminder, "Pause automatic installs", skipped builds and "already told you".
    /// </summary>
    private static void Announce(BuildInfo latest, VlcArch arch, SelfUpdateInfo? self, bool preCached)
    {
        if (BackgroundCheck.IsQuietNow()) return;

        var state = StateStore.Load();
        if (!state.BackgroundCheck || BackgroundCheck.IsSnoozed(state)) return;

        var wantBuild = !state.IsAutoUpdatePaused()
                        && state.SkippedBuild != latest.Folder
                        && state.LastNotifiedBuild != latest.Folder;

        var wantSelf = self is { } s
                       && state.LastNotifiedSelfVersion != s.Version.ToString()
                       && state.SelfUpdateLaterVersion != s.Version.ToString();

        if (!wantBuild && !wantSelf) return;

        var update = (Strings.UpdateNow, $"{Protocol}:update");
        var remind = (Strings.ToastRemind, $"{Protocol}:snooze?build={latest.Folder}");

        var shown = (wantBuild, wantSelf) switch
        {
            (true, true) => Toast.Show("vlc-update", "vlc", Strings.BackgroundBothTitle,
                Strings.BackgroundBoth(latest.Folder, arch, self!.Version),
                update, (Strings.ToastSkip, $"{Protocol}:skip?build={latest.Folder}"), remind),

            (true, false) => Toast.Show("vlc-update", "vlc", Strings.NightlyTitle,
                preCached ? Strings.BackgroundDownloaded(latest.Folder, arch) : Strings.NightlyBody(latest.Folder, arch),
                update, (Strings.ToastSkip, $"{Protocol}:skip?build={latest.Folder}"), remind),

            _ => Toast.Show("vnu-self", "vnu", Strings.SelfUpdateNotificationTitle,
                Strings.SelfUpdateNotificationBody(self!.Version) + (self.PreRelease ? " (pre-release)" : ""),
                update, remind)
        };

        if (!shown) return; // Windows ignored the toast: tell the user again next time

        state = StateStore.Load();
        if (wantBuild) state.LastNotifiedBuild = latest.Folder;
        if (wantSelf) state.LastNotifiedSelfVersion = self!.Version.ToString();
        state.LastBackgroundRun = DateTime.Now;
        StateStore.Save(state);
    }

    /// <summary>Remembers what the run found, so Settings can show it, and adds one activity line.</summary>
    private static void Record(BackgroundResult result, bool notify)
    {
        var state = StateStore.Load();
        if (!state.BackgroundCheck) return;
        state.LastBackgroundRun = DateTime.Now;
        state.LastBackgroundResult = result.Summary;
        StateStore.Save(state);

        if (notify) ActivityLog.Add(Strings.BackgroundActivity, result.Summary);
    }
}
