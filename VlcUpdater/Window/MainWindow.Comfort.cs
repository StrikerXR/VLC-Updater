using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using VlcUpdater.Services;
using VlcUpdater.Views;

namespace VlcUpdater;

/// <summary>Small comforts: keep the window on top, the check interval, "Reset settings" and "Stop skipping". Wiring is in MainWindow.xaml.cs.</summary>
public sealed partial class MainWindow
{
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool FlashWindow(IntPtr hwnd, bool invert);

    /// <summary>No sleep in the middle of a download or install.</summary>
    private static void KeepAwake(bool on) => SetThreadExecutionState(on ? 0x80000001u : 0x80000000u);

    /// <summary>A long job finished while you were elsewhere: flash the taskbar button.</summary>
    private void FlashIfAway(DateTime started)
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        if (DateTime.Now - started > TimeSpan.FromSeconds(5) && GetForegroundWindow() != hwnd) FlashWindow(hwnd, true);
    }

    private void RestoreTab()
    {
        if (_state.LastTab > 0 && _state.LastTab < Tabs.Items.Count) Tabs.SelectedItem = Tabs.Items[_state.LastTab];
    }

    private void SaveWindow()
    {
        _state.LastTab = Tabs.Items.IndexOf(Tabs.SelectedItem);
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Restored })
        {
            (_state.WindowX, _state.WindowY) = (AppWindow.Position.X, AppWindow.Position.Y);
            (_state.WindowW, _state.WindowH) = (AppWindow.Size.Width, AppWindow.Size.Height);
        }
        StateStore.Save(_state);
    }

    private void ApplyAlwaysOnTop()
    {
        if (AppWindow.Presenter is OverlappedPresenter p) p.IsAlwaysOnTop = _state.AlwaysOnTop;
    }

    private void ApplyCheckInterval()
    {
        _autoCheckTimer.Stop();
        _autoCheckTimer.Interval = TimeSpan.FromHours(_state.AutoCheckHours);
        _autoCheckTimer.Start();
    }

    /// <summary>Puts every option back to its default after asking. Never touches VLC, the history, the cache or the background task.</summary>
    private async Task ResetSettingsAsync()
    {
        if (_busy) return;
        var ask = new ContentDialog
        {
            XamlRoot = Root.XamlRoot,
            Title = Strings.ResetTitle,
            Content = Strings.ResetBody,
            PrimaryButtonText = Strings.ResetConfirm,
            CloseButtonText = Strings.Cancel,
            DefaultButton = ContentDialogButton.Close
        };
        if (await ShowDialogAsync(ask) != ContentDialogResult.Primary) return;

        var d = new AppState();
        _state.YtDlpAutoUpdate = d.YtDlpAutoUpdate;
        _state.WingetCheck = d.WingetCheck;
        _state.AutoUpdate = d.AutoUpdate;
        _state.LaunchAfterUpdate = d.LaunchAfterUpdate;
        _state.WaitForVlc = d.WaitForVlc;
        _state.CacheKeep = d.CacheKeep;
        _state.AutoCheckHours = d.AutoCheckHours;
        _state.AlwaysOnTop = d.AlwaysOnTop;
        _state.AutoUpdateSelf = d.AutoUpdateSelf;
        _state.AllowPreRelease = d.AllowPreRelease;
        _state.ArchOverride = d.ArchOverride;
        _state.AccentColor = d.AccentColor;
        _state.ShowWhatsNew = d.ShowWhatsNew;
        _state.HighlightChanges = d.HighlightChanges;
        _state.RemoveVlcShortcut = d.RemoveVlcShortcut;
        _state.AutoUpdatePausedUntil = d.AutoUpdatePausedUntil;
        StateStore.Save(_state);

        Settings.Load(_state);
        ToolsTab.Load(_state);
        RefreshHighlight();
        ApplyAccent();
        ApplyAlwaysOnTop();
        ApplyCheckInterval();
        foreach (var arch in ArchInfo.Supported) PruneCache(arch);
        Builds.Refresh();
        RefreshUndo();
        Status.Set(Strings.ResetDone, Strings.ResetDoneDetail, Phase.Good);
        await RunGuardedAsync(CheckFlowAsync); // CPU type or pre-release choice may have changed
    }

    /// <summary>"Stop skipping": the skipped build can be offered again, so look again right away.</summary>
    private async Task ClearSkipAsync()
    {
        if (_busy || _state.SkippedBuild is not { } folder) return;
        _state.SkippedBuild = null;
        StateStore.Save(_state);
        Builds.SetSkipped(null);
        await RunGuardedAsync(CheckFlowAsync);
        if (_pending is null) Status.Set(Strings.SkipCleared, Strings.SkipClearedDetail(folder), Phase.Good);
    }
}
