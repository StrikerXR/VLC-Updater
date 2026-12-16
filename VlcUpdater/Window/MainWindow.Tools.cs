using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using VlcUpdater.Services;

namespace VlcUpdater;

/// <summary>yt-dlp auto update and the optional winget upgrade prompt.</summary>
public sealed partial class MainWindow
{
    private bool _toolsBusy;

    private async Task UpdateYtDlpAsync(bool manual = false)
    {
        // Never run a tool found on the user's PATH with admin rights.
        if (_toolsBusy || Elevation.IsElevated) return;
        _toolsBusy = true;
        try
        {
            var version = await Tools.YtDlpVersionAsync(_cts.Token);
            ToolsTab.SetYtDlp(version);
            if (version is null) return; // not installed: stays off until a later start finds it
            if (!manual && !_state.YtDlpAutoUpdate) { await RefreshYtDlpAsync(); return; }
            var result = await Tools.YtDlpUpdateAsync(_cts.Token);
            if (result is { } r) Note("yt-dlp", r.Text, r.Ok ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
            else if (manual) Note("yt-dlp", $"Already up to date ({version})", InfoBarSeverity.Informational);
            await RefreshYtDlpAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { CrashLog.Write(ex); }
        catch (OperationCanceledException) { }
        finally { _toolsBusy = false; }
    }

    private async Task RefreshYtDlpAsync()
    {
        var version = await Tools.YtDlpVersionAsync(_cts.Token);
        ToolsTab.SetYtDlp(version);
        if (version is null) return;
        var current = await Tools.YtDlpChannelAsync(_cts.Token);
        ToolsTab.SetChannels(await Tools.YtDlpChannelsAsync(_cts.Token), current);
    }

    private async Task SwitchChannelAsync(string channel)
    {
        if (_toolsBusy || Elevation.IsElevated) return;
        _toolsBusy = true;
        try
        {
            Note("yt-dlp", $"Switching to {channel}…", InfoBarSeverity.Informational);
            var r = await Tools.YtDlpSwitchAsync(channel, _cts.Token);
            Note("yt-dlp", r.Text, r.Ok ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
            await RefreshYtDlpAsync();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { CrashLog.Write(ex); }
        finally { _toolsBusy = false; }
    }

    private void Note(string title, string text, InfoBarSeverity severity)
    {
        ToolBar.Title = title;
        ToolBar.Message = text;
        ToolBar.Severity = severity;
        ToolBar.IsOpen = true;
    }

    private async Task CheckWingetAsync(bool manual = false)
    {
        if (!manual && !_state.WingetCheck) return;
        try
        {
            if (manual) Note("winget", "Checking for upgrades…", InfoBarSeverity.Informational);
            var (upgrades, unreadable) = await Tools.WingetListAsync(_cts.Token);
            upgrades.RemoveAll(u => _state.HiddenWingetIds.Contains(u.Id, StringComparer.OrdinalIgnoreCase));
            if (upgrades.Count == 0 && !unreadable)
            {
                if (manual) Note("winget", "Nothing to upgrade, or winget isn't available.", InfoBarSeverity.Informational);
                return;
            }
            ToolBar.IsOpen = false;

            var boxes = upgrades.Select(u => new CheckBox { Content = $"{u.Name}  ({u.Id})", Tag = u.Id }).ToList();
            var panel = new StackPanel();
            if (boxes.Count > 0)
            {
                var all = new HyperlinkButton { Content = "Select all / none" };
                all.Click += (_, _) =>
                {
                    var on = boxes.Any(b => b.IsChecked != true);
                    boxes.ForEach(b => b.IsChecked = on);
                };
                panel.Children.Add(all);
                foreach (var box in boxes)
                {
                    var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                    var hide = new HyperlinkButton { Content = "Always hide" };
                    hide.Click += (_, _) =>
                    {
                        _state.HiddenWingetIds.Add((string)box.Tag);
                        StateStore.Save(_state);
                        ToolsTab.Load(_state);
                        box.IsChecked = false;
                        row.Visibility = Visibility.Collapsed;
                    };
                    row.Children.Add(box);
                    row.Children.Add(hide);
                    panel.Children.Add(row);
                }
            }
            else panel.Children.Add(new TextBlock { Text = "The list couldn't be read. Run winget upgrade --all? This includes hidden apps.", TextWrapping = TextWrapping.Wrap });

            var result = await ShowDialogAsync(new ContentDialog
            {
                XamlRoot = Root.XamlRoot,
                Title = "App upgrades available",
                Content = new ScrollViewer { Content = panel, MaxHeight = 360 },
                PrimaryButtonText = boxes.Count > 0 ? "Upgrade selected" : "Upgrade all",
                CloseButtonText = "Not now"
            });
            if (result != ContentDialogResult.Primary) return;
            if (boxes.Count == 0) Tools.WingetUpgrade(null);
            else
            {
                var ids = boxes.Where(b => b.IsChecked == true).Select(b => (string)b.Tag).ToList();
                if (ids.Count > 0) Tools.WingetUpgrade(ids);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { CrashLog.Write(ex); }
    }
}
