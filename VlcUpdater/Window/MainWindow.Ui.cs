using Microsoft.UI.Xaml.Controls;
using VlcUpdater.Services;
using VlcUpdater.Views;

namespace VlcUpdater;

/// <summary>Activity log, one-at-a-time dialogs and build number highlighting.</summary>
public sealed partial class MainWindow
{
    private void OnStatusSettled(object? sender, StatusSettled s) =>
        Builds.SetActivity(ActivityLog.Add(s.Title, s.Detail));

    private void OnActivityClearRequested(object? sender, EventArgs e) =>
        Builds.SetActivity(ActivityLog.Clear());

    private readonly SemaphoreSlim _dialogGate = new(1, 1);

    private async Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog)
    {
        await _dialogGate.WaitAsync(_cts.Token);
        try { return await dialog.ShowAsync(); }
        finally { _dialogGate.Release(); }
    }

    private (string From, string To)? _justUpdated;

    private void RefreshHighlight()
    {
        Tiles.ClearHighlight();
        if (!_state.HighlightChanges) return;

        if (_justUpdated is { } done && _state.InstalledBuild == done.To)
            Tiles.ShowUpdated(done.From, done.To);
        else if (_state.InstalledBuild is { } have && _latest is { } latest &&
                 string.CompareOrdinal(have, latest.Folder) < 0)
            Tiles.ShowPending(have, latest.Folder);
    }
}
