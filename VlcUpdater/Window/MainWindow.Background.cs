using Microsoft.UI.Xaml.Controls;
using VlcUpdater.Services;
using VlcUpdater.Views;

namespace VlcUpdater;

/// <summary>
/// The optional background check, from the window's side: keep the scheduled task in line with AppState
/// (switch, interval, install path, version), show when it last ran, and let Settings run one on demand.
/// The schedule lives in Services/BackgroundCheck.cs + ScheduledTask.cs, the run in Services/BackgroundRun.cs.
/// Nothing here installs anything.
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>On launch: rebuild the task if the interval, path or version changed, or remove it when it is off.</summary>
    private async Task SyncBackgroundOnStartAsync()
    {
        if (Portable.IsPortable || !SelfUpdater.IsInstalledCopy())
        {
            Settings.SetBackgroundStatus(Portable.IsPortable ? Strings.BackgroundInstalledOnly
                : BackgroundCheck.Describe(_state));
            return;
        }

        try
        {
            var signature = await Task.Run(() => BackgroundCheck.Sync(_state));
            if (!string.Equals(_state.BackgroundTaskSignature, signature, StringComparison.Ordinal))
            {
                _state.BackgroundTaskSignature = signature;
                StateStore.Save(_state);
            }
            Settings.SetBackgroundStatus(BackgroundCheck.Describe(_state));
        }
        catch (Exception ex)
        {
            Settings.SetBackgroundStatus(Strings.BackgroundTaskFailed(ex.Message));
        }
    }

    /// <summary>The switch was flipped: create or remove the task, and put the switch back if Windows refuses.</summary>
    private async Task ApplyBackgroundSwitchAsync(bool on)
    {
        Settings.SetBackgroundBusy(true);
        try
        {
            _state.BackgroundTaskSignature = await Task.Run(() => BackgroundCheck.Sync(_state));
            if (!on)
            {
                _state.LastNotifiedBuild = null;
                _state.LastNotifiedSelfVersion = null;
                _state.BackgroundSnoozeUntil = null;
            }
            StateStore.Save(_state);
            Settings.SetBackgroundStatus(BackgroundCheck.Describe(_state));
        }
        catch (Exception ex)
        {
            _state.BackgroundCheck = !on; // Windows refused: keep the switch honest
            StateStore.Save(_state);
            Settings.ReloadBackground();
            await ShowDialogAsync(new ContentDialog
            {
                XamlRoot = Root.XamlRoot,
                Title = on ? Strings.BackgroundOnFailed : Strings.BackgroundOffFailed,
                Content = ex.Message,
                CloseButtonText = Strings.Ok
            });
        }
        finally
        {
            Settings.SetBackgroundBusy(false);
        }
    }

    /// <summary>A new interval was picked: the task has to be recreated with it (Sync notices the new signature).</summary>
    private async Task ResyncBackgroundTaskAsync()
    {
        Settings.SetBackgroundBusy(true);
        try
        {
            _state.BackgroundTaskSignature = await Task.Run(() => BackgroundCheck.Sync(_state));
            StateStore.Save(_state);
            Settings.SetBackgroundStatus(BackgroundCheck.Describe(_state));
        }
        catch (Exception ex)
        {
            Settings.SetBackgroundStatus(Strings.BackgroundTaskFailed(ex.Message));
        }
        finally
        {
            Settings.SetBackgroundBusy(false);
        }
    }

    /// <summary>
    /// "Run a check now": exactly what the scheduled task would do, but without a notification, so the user can see
    /// the result in the card and in the activity log. Wrapped in RunGuardedAsync by the caller.
    /// </summary>
    private async Task RunBackgroundCheckNowAsync()
    {
        Status.Set(Strings.BackgroundChecking, null, Phase.Working);

        var result = await BackgroundRun.RunAsync(notify: false, Ct);

        var fresh = StateStore.Load();
        _state.LastBackgroundRun = fresh.LastBackgroundRun;
        _state.LastBackgroundResult = fresh.LastBackgroundResult;
        _state.BackgroundSnoozeUntil = fresh.BackgroundSnoozeUntil;
        Settings.SetBackgroundStatus(BackgroundCheck.Describe(_state));
        Builds.SetActivity(ActivityLog.Load());
        Status.Set(Strings.BackgroundCheckDone, result.Summary, Phase.Good);
    }
}
