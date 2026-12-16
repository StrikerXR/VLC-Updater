using VlcUpdater.Services;
using VlcUpdater.Views;

namespace VlcUpdater;

/// <summary>
/// Updating THIS app from its GitHub Releases (stable, or pre-releases when the setting is on).
/// A new version first shows the full "What's new" dialog (once per version); "Update and restart" installs it,
/// "Later" leaves the banner up without asking again for that version. A portable copy can't replace itself: the
/// banner's main button opens the download page instead. The background check may have fetched the setup already,
/// which <see cref="SelfUpdater.DownloadAsync"/> then reuses.
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>Returns true if the app is restarting into a new version (so the caller must stop).</summary>
    private async Task<bool> SelfUpdateCheckAsync()
    {
        Banner.Hide();
        _selfUpdate = null;

        // A copy run from a build folder or debugger must never overwrite the installed app.
        // A portable copy may look for updates (and show their notes) but never installs one.
        var installed = SelfUpdater.IsInstalledCopy();
        if (!installed && !Portable.IsPortable) return false;

        SelfUpdateInfo? info;
        try { info = await SelfUpdater.CheckAsync(_state.AllowPreRelease, Ct); }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested || _opCts?.IsCancellationRequested == true) { throw; }
        catch (RateLimitedException ex)
        {
            // Not worth blocking the VLC check: say when GitHub will answer again and carry on.
            Banner.ShowNotice(Strings.WentWrong, Strings.RateLimited(ex.ResetAt), Strings.Ok);
            return false;
        }
        catch { return false; } // GitHub unreachable: not worth blocking the VLC check
        if (info is null) return false;

        _selfUpdate = info;
        var later = _state.SelfUpdateLaterVersion == info.Version.ToString();

        // The full "What's new" dialog, once per version, unless the user already said "Later" to this one.
        if (_state.ShowWhatsNew && !later && _promptedThisRun != info.Version.ToString())
        {
            _promptedThisRun = info.Version.ToString();
            if (await ShowUpdateDialogAsync(info, installed))
                return await InstallOrOpenAsync(info, installed);
        }
        // Dialog switched off: the old behaviour (silent when automatic updating is on, a banner otherwise).
        else if (installed && _state.AutoUpdateSelf && !_state.ShowWhatsNew && !later)
        {
            return await InstallOrOpenAsync(info, installed);
        }

        ShowSelfBanner(info, installed, later);
        return false;
    }

    /// <summary>The "a newer updater is ready" card: version, size, date, notes and the main action.</summary>
    private void ShowSelfBanner(SelfUpdateInfo info, bool installed, bool later)
    {
        var detail = Format.Join(
            installed ? Strings.SelfBannerRange(info.Version) : Strings.SelfAvailablePortable(info),
            Strings.SelfBannerMeta(info),
            later ? Strings.SelfLaterNote(info.Version) : null);

        Banner.ShowUpdate(
            installed ? Strings.SelfBannerTitle(info.Version) : Strings.SelfBannerPortable(info.Version),
            detail,
            installed ? Strings.UpdateAndRestart : Strings.OpenDownloadPage,
            showNotes: info.Notes.Length > 0);
    }

    /// <summary>The banner's main button: install it (installed copy) or open the release page (portable).</summary>
    private async Task StartSelfUpdateAsync()
    {
        if (_selfUpdate is not { } info) return;
        if (!SelfUpdater.IsInstalledCopy()) { OpenUrl(info.PageUrl); return; }
        await RunGuardedAsync(() => ApplySelfUpdateAsync(info));
    }

    /// <summary>"What's new" on the banner: the release notes, without installing anything.</summary>
    private async Task ShowSelfUpdateNotesAsync()
    {
        if (_selfUpdate is not { } info) return;
        try
        {
            await ShowDialogAsync(new WhatsNewDialog(Root.XamlRoot, Strings.UpdateDialogTitle(info.Version),
                Strings.SelfUpdateRange(info.Version),
                info.Notes.Length > 0 ? info.Notes : Strings.NoNotes,
                primary: null, Strings.Close));
        }
        catch { /* a dialog must never break the check flow */ }
    }

    /// <summary>"Later": stop asking about this version until a newer one appears. The next check still looks.</summary>
    private void DismissSelfUpdate()
    {
        if (_selfUpdate is { } info) _state.SelfUpdateLaterVersion = info.Version.ToString();
        StateStore.Save(_state);
        Banner.Hide();
    }

    /// <summary>Installs the update (installed copy) or opens the release page (portable). True = we are restarting.</summary>
    private async Task<bool> InstallOrOpenAsync(SelfUpdateInfo info, bool installed)
    {
        if (!installed)
        {
            OpenUrl(info.PageUrl);
            ShowSelfBanner(info, installed: false, later: false);
            return false;
        }

        try
        {
            await ApplySelfUpdateAsync(info);
            return true;
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            Banner.ShowNotice(Strings.WentWrong, Strings.SelfFailed(ex.Message), Strings.Ok);
            return false; // a broken self-update must not stop VLC from updating
        }
    }

    private static void OpenUrl(string url)
    {
        try { Elevation.OpenAsUser(url); }
        catch { /* no default browser: nothing sensible to do */ }
    }

    private async Task ApplySelfUpdateAsync(SelfUpdateInfo info)
    {
        Banner.Hide();
        Status.Set(Strings.SelfUpdating, Strings.SelfUpdateRange(info.Version), Phase.Download);
        Status.SetBar(true, indeterminate: false);

        var path = await SelfUpdater.DownloadAsync(info, MakeProgress(Strings.SelfUpdating), Ct);

        Status.Set(Strings.Restarting, Strings.RestartingDetail(info.Version), Phase.Working);
        Status.SetBar(true);
        SelfUpdater.LaunchInstaller(path);

        // It worked: forget any "Later", so the next version is offered properly again.
        _state.SelfUpdateLaterVersion = null;
        StateStore.Save(_state);

        await Task.Delay(400); // let the installer window appear, then get out of its way
        Close();
    }
}
