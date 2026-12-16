using VlcUpdater.Services;
using VlcUpdater.Views;

namespace VlcUpdater;

/// <summary>The "check for updates" flow: this updater first, then VLC. Decides what the status card says.</summary>
public sealed partial class MainWindow
{
    private (VlcInstall? Install, VlcArch Target) ResolveTarget()
    {
        var inst = VlcLocator.Find();
        var target = ArchInfo.ParseKey(_state.ArchOverride) ?? inst?.Arch ?? ArchInfo.Native;
        if (!ArchInfo.Supported.Contains(target)) target = ArchInfo.Native;
        return (inst, target);
    }

    /// <summary>A pause that ran out while the window was open: forget it, so the Settings picker says "Not paused" again.</summary>
    private void ClearExpiredPause()
    {
        if (_state.AutoUpdatePausedUntil is null || _state.IsAutoUpdatePaused()) return;
        _state.AutoUpdatePausedUntil = null;
        StateStore.Save(_state);
        Settings.RefreshPause();
    }

    private async Task CheckFlowAsync()
    {
        ClearExpiredPause();
        _justUpdated = null; // the "what changed" highlight is shown once
        _pending = null;
        _pendingIsSwitch = false;

        if (Environment.OSVersion.Version.Build < AppConfig.MinWindowsBuild)
        {
            Status.Set(Strings.OsTooOld, Strings.OsTooOldDetail, Phase.Bad);
            return;
        }

        Status.Set(Strings.Checking, Strings.CheckingDetail, Phase.Working);

        // 1) This updater first. If it replaced itself, this process is exiting.
        if (await SelfUpdateCheckAsync()) return;

        // 2) Then VLC.
        var (vlc, target) = ResolveTarget();
        _target = target;
        _updates.Arch = target;

        Status.Set(Strings.CheckingVlc, Strings.ChannelDetail(target), Phase.Working);
        var folders = await _updates.ListFoldersAsync(Ct);
        var latest = await _updates.GetLatestAsync(folders, Ct);
        _latest = latest;

        _state.LastChecked = DateTime.Now;
        Builds.SetBuilds(folders, target);
        Tiles.SetInstalled(_state.InstalledBuild, vlc?.Arch ?? ArchInfo.ParseKey(_state.InstalledArch));
        Tiles.SetLatest(latest);

        // First run with VLC already installed: we don't know which nightly it is, so ask (see MainWindow.FirstRun.cs).
        if (_state.InstalledBuild is null && vlc is not null && (vlc.Arch is null || vlc.Arch == target))
        {
            StateStore.Save(_state);
            Actions.SetLastChecked(_state.LastChecked);

            if (await IdentifyInstalledAsync(latest, target, folders) is not { } have)
            {
                await InstallBuildAsync(latest); // unknown or old: install the newest to be safe
                return;
            }

            _state.InstalledBuild = have;
            _state.InstalledHash = have == latest.Folder ? latest.Hash : (await _updates.ResolveAsync(have, Ct))?.Hash;
            _state.InstalledArch = target.Key();
            StateStore.Save(_state);
            Tiles.SetInstalled(have, target);

            if (have == latest.Folder)
            {
                Status.Set(Strings.FirstRun, Strings.FirstRunDetail, Phase.Good);
                return;
            }
            // An older build: carry on below, so auto-update, pause and skip behave as usual.
        }

        StateStore.Save(_state);
        Actions.SetLastChecked(_state.LastChecked);

        var archSwitch = vlc?.Arch is { } installedArch && installedArch != target;

        if (vlc is not null && !archSwitch && string.CompareOrdinal(_state.InstalledBuild, latest.Folder) >= 0)
        {
            Status.Set(Strings.UpToDate, Strings.UpToDateDetail(target), Phase.Good);
            return;
        }

        // Never switch CPU type behind the user's back, even with auto-update on.
        if (archSwitch)
        {
            _pending = latest;
            _pendingIsSwitch = true;
            Status.Set(Strings.SwitchBuild, Strings.SwitchDetail(vlc!.Arch!.Value, target, latest.Folder), Phase.Warn);
            return;
        }

        // The user chose to skip exactly this nightly: stay put until a newer one appears.
        if (_state.SkippedBuild == latest.Folder)
        {
            Status.Set(Strings.SkippedTitle, Strings.SkippedDetail(latest.Folder), Phase.Good);
            return;
        }

        if (!_state.AutoUpdate)
        {
            _pending = latest;
            Status.Set(Strings.UpdateAvailable, Strings.UpdateDetail(_state.InstalledBuild, latest.Folder), Phase.Warn);
            return;
        }

        // Paused: hold the install until "Update now" (or until the pause runs out), and say until when.
        if (_state.AutoUpdatePausedUntil is { } until && _state.IsAutoUpdatePaused())
        {
            _pending = latest;
            Status.Set(Strings.PausedTitle, Strings.PausedDetail(latest.Folder, until), Phase.Warn);
            return;
        }

        await InstallBuildAsync(latest);
    }
}
