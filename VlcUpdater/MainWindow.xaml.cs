using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using VlcUpdater.Services;
using VlcUpdater.Views;

namespace VlcUpdater;

/// <summary>
/// The window's state and wiring. The actual work is split by topic, one file each:
///   MainWindow.Chrome.cs      title bar, backdrop, icon, size
///   MainWindow.Check.cs       "check for updates" flow
///   MainWindow.Install.cs     download + install flow, progress
///   MainWindow.SelfUpdate.cs  updating this updater (banner, notes, install)
///   MainWindow.Background.cs  the optional background check (task sync, "run a check now")
///   MainWindow.Vlc.cs         closing/reopening VLC, dialogs
///   MainWindow.Changes.cs     the "commits since" tab and behind-count tile
///   MainWindow.Undo.cs        "Undo last update"
///   MainWindow.FirstRun.cs    the first-run "Is this the latest nightly?" question
///   MainWindow.Comfort.cs     keep on top, check interval, reset settings, un-skip
///   MainWindow.Activity.cs    the activity log (Builds tab)
///   MainWindow.Dialogs.cs     one dialog at a time
///   MainWindow.Highlight.cs   changed digits on the tiles
///   MainWindow.Admin.cs       administrator-only tools
/// </summary>
public sealed partial class MainWindow : Window
{
    private readonly UpdateService _updates = new();
    private readonly CancellationTokenSource _cts = new();   // the window: cancelled when it closes
    private CancellationTokenSource? _opCts;                  // one action: cancelled by the Cancel button too
    private readonly AppState _state = StateStore.Load();

    private readonly DispatcherTimer _autoCheckTimer = new();
    private DispatcherTimer? _retryTimer;

    private BuildInfo? _pending;        // an update waiting for the user to press "Update now"
    private BuildInfo? _latest;         // newest build found by the last check
    private SelfUpdateInfo? _selfUpdate;
    private VlcArch _target = ArchInfo.Native;
    private bool _pendingIsSwitch;  // the waiting update changes CPU type (can't be skipped)
    private bool _busy, _started, _closed;

    private CancellationToken Ct => _opCts?.Token ?? _cts.Token;

    public MainWindow()
    {
        InitializeComponent();
        Title = AppConfig.AppName;
        SetupWindow();
        ApplyAccent();

        _state.CacheKeep = Math.Clamp(_state.CacheKeep, AppConfig.CacheKeepChoices.Min(), AppConfig.CacheKeepChoices.Max());
        Settings.Load(_state);
        ToolsTab.Load(_state);
        SelfUpdater.CleanupStale();
        Builds.Refresh();
        Builds.SetHistory(_state.History);
        Builds.SetActivity(ActivityLog.Load());
        Tiles.SetInstalled(_state.InstalledBuild, ArchInfo.ParseKey(_state.InstalledArch));
        Actions.SetLastChecked(_state.LastChecked);
        RefreshUndo();
        Builds.SetSkipped(_state.SkippedBuild);
        _state.AutoCheckHours = Math.Clamp(_state.AutoCheckHours, AppConfig.AutoCheckChoices.Min(), AppConfig.AutoCheckChoices.Max());
        ApplyAlwaysOnTop();
        RestoreTab();
        StartSnow();
        VersionText.Text = Net.CurrentVersion.ToString();
        AdminBadge.Visibility = Elevation.IsElevated ? Visibility.Visible : Visibility.Collapsed;

        // wiring: views raise events, this file decides what they mean
        Status.CancelClicked += (_, _) => _opCts?.Cancel();
        Status.Settled += OnStatusSettled;
        Banner.UpdateRequested += async (_, _) => await StartSelfUpdateAsync();
        Banner.NotesRequested += async (_, _) => await ShowSelfUpdateNotesAsync();
        Banner.LaterRequested += (_, _) => DismissSelfUpdate();
        Actions.PrimaryClicked += async (_, _) =>
        {
            _retryTimer?.Stop();
            if (_pending is { } build) await RunGuardedAsync(() => InstallBuildAsync(build));
            else await RunGuardedAsync(CheckFlowAsync);
        };
        Settings.RecheckRequested += async (_, _) =>
        {
            _retryTimer?.Stop();
            await RunGuardedAsync(CheckFlowAsync);
        };
        Settings.AccentChanged += (_, _) => ApplyAccent();
        Settings.WhatsNewRequested += async (_, _) => await ShowCurrentNotesAsync();
        Settings.BackgroundChanged += async (_, on) => await ApplyBackgroundSwitchAsync(on);
        Settings.BackgroundIntervalChanged += async (_, _) => await ResyncBackgroundTaskAsync();
        Settings.BackgroundCheckNowRequested += async (_, _) =>
        {
            if (_state.BackgroundCheck) await RunGuardedAsync(RunBackgroundCheckNowAsync);
        };
        Settings.CacheKeepChanged += (_, _) =>
        {
            foreach (var arch in ArchInfo.Supported) PruneCache(arch);
            Builds.Refresh();
            RefreshUndo();
        };
        Settings.AlwaysOnTopChanged += (_, _) => ApplyAlwaysOnTop();
        Settings.CheckIntervalChanged += (_, _) => ApplyCheckInterval();
        Settings.ResetRequested += async (_, _) => await ResetSettingsAsync();
        Settings.HighlightChanged += (_, _) => RefreshHighlight();
        Settings.RebuildCacheRequested += async (_, _) => await RunGuardedAsync(RebuildPluginCacheAsync);
        Builds.UnskipRequested += async (_, _) => await ClearSkipAsync();
        Builds.ActivityClearRequested += OnActivityClearRequested;
        Actions.SkipClicked += (_, _) => SkipPendingBuild();
        Actions.UndoClicked += async (_, _) =>
        {
            _retryTimer?.Stop();
            await RunGuardedAsync(UndoLastUpdateAsync);
        };
        Builds.InstallRequested += async (_, folder) =>
        {
            _retryTimer?.Stop();
            await RunGuardedAsync(() => InstallFolderAsync(folder));
        };

        ToolsTab.YtDlpNowRequested += async (_, _) => await UpdateYtDlpAsync(manual: true);
        ToolsTab.WingetNowRequested += async (_, _) => await CheckWingetAsync(manual: true);
        ToolsTab.ChannelRequested += async (_, c) => await SwitchChannelAsync(c);
        ToolsTab.SetupRequested += async (_, _) => { if (!_busy) await RunSetupAsync(); };

        ThemeService.ListenToSystemAccent(() =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (_state.AccentColor == "system") ApplyAccent();
            });
        });

        // Periodic check while the app stays open
        _autoCheckTimer.Interval = TimeSpan.FromHours(_state.AutoCheckHours);
        _autoCheckTimer.Tick += async (_, _) =>
        {
            if (!_busy && _state.AutoUpdate)
                await RunGuardedAsync(CheckFlowAsync);
        };
        _autoCheckTimer.Start();

        // The optional background check: re-create the task when the switch, the interval or this build changed.
        _ = SyncBackgroundOnStartAsync();

        Closed += (_, _) =>
        {
            SaveWindow();
            _closed = true;
            _autoCheckTimer.Stop();
            _retryTimer?.Stop();
            _cts.Cancel();
        };

        Root.Loaded += async (_, _) =>
        {
            if (_started) return;
            _started = true;
            await ShowJustUpdatedAsync(); // after an update: what changed (once)
            if (!_state.SetupDone) await RunSetupAsync();
            var ytdlp = UpdateYtDlpAsync(); // runs beside the VLC check
            await RunGuardedAsync(CheckFlowAsync);

            // Opened by the notification's "Update now" button: go straight on to the install (it still asks about
            // closing VLC, and never changes CPU type without asking).
            if (LaunchIntent.Current.Kind == IntentKind.Update && _pending is { } waiting && !_pendingIsSwitch)
                await RunGuardedAsync(() => InstallBuildAsync(waiting));
            LaunchIntent.Current = LaunchIntent.None;
            await ytdlp;
            await CheckWingetAsync();
        };
    }

    /// <summary>"Skip this build": remember it, so neither auto-update nor "Update now" offers it again.</summary>
    private void SkipPendingBuild()
    {
        if (_busy || _pendingIsSwitch || _pending is not { } build) return;
        _state.SkippedBuild = build.Folder;
        StateStore.Save(_state);
        _pending = null;
        Builds.SetSkipped(build.Folder);
        Status.Set(Strings.SkippedTitle, Strings.SkippedDetail(build.Folder), Phase.Good);
        Actions.SetPrimary(updateWaiting: false);
    }

    private void ApplyAccent()
    {
        ThemeService.ApplyAccent(_state.AccentColor);
        Status.RefreshTheme();
    }

    private void Tabs_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (Changes is null || Settings is null || Builds is null || ToolsTab is null) return; // fires once while the XAML loads
        var i = sender.Items.IndexOf(sender.SelectedItem);
        Changes.Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed;
        Settings.Visibility = i == 1 ? Visibility.Visible : Visibility.Collapsed;
        ToolsTab.Visibility = i == 3 ? Visibility.Visible : Visibility.Collapsed;
        Builds.Visibility = i == 2 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetBusy(bool busy)
    {
        Actions.SetBusy(busy);
        Builds.SetBusy(busy);
        Settings.SetBusy(busy);
        Banner.SetBusy(busy);
    }

    private void ScheduleRetry()
    {
        if (_closed || !_state.AutoUpdate) return;
        _retryTimer?.Stop();
        _retryTimer = new DispatcherTimer { Interval = AppConfig.NetworkRetryDelay };
        _retryTimer.Tick += async (_, _) =>
        {
            _retryTimer?.Stop();
            if (!_busy && !_closed && _state.AutoUpdate)
                await RunGuardedAsync(CheckFlowAsync);
        };
        _retryTimer.Start();
    }

    /// <summary>Common wrapper: busy state, buttons, cancellation and error handling for every action.</summary>
    private async Task RunGuardedAsync(Func<Task> work)
    {
        if (_busy) return;
        _retryTimer?.Stop();
        _busy = true;
        SetBusy(true);
        Status.SetBar(true);
        Status.SetCancel(visible: false);

        _opCts?.Dispose();
        _opCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);

        var started = DateTime.Now;
        KeepAwake(true);
        try
        {
            await work();
        }
        catch (OperationCanceledException) when (_closed)
        {
            // window closed
        }
        catch (OperationCanceledException) when (_opCts.IsCancellationRequested)
        {
            Status.Set(Strings.CancelledTitle, Strings.CancelledDetail, Phase.Warn);
        }
        catch (OperationCanceledException)
        {
            Status.Set(Strings.Timeout, Strings.TimeoutDetail, Phase.Bad);
            ScheduleRetry();
        }
        catch (HttpRequestException ex)
        {
            Status.Set(Strings.WentWrong, ex.Message, Phase.Bad);
            ScheduleRetry();
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            Status.Set(Strings.UpdateCancelled, Strings.UacDeclined, Phase.Warn);
        }
        catch (Exception ex)
        {
            Status.Set(Strings.WentWrong, ex.Message, Phase.Bad);
        }
        finally
        {
            _busy = false;
            KeepAwake(false);
            if (!_closed) FlashIfAway(started);
            if (!_closed)
            {
                Status.SetCancel(visible: false);
                Status.SetBar(false);
                SetBusy(false);
                Actions.SetPrimary(updateWaiting: _pending is not null, canSkip: _pending is not null && !_pendingIsSwitch);
                RefreshUndo();
                RefreshHighlight();
                Builds.SetSkipped(_state.SkippedBuild);
                _ = RefreshChangesAsync();
            }
        }
    }
}
