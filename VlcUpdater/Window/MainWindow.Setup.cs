using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using VlcUpdater.Services;

namespace VlcUpdater;

/// <summary>The multi-step first-run setup. Also reachable from Settings.</summary>
public sealed partial class MainWindow
{
    private async Task RunSetupAsync()
    {
        static ToggleSwitch Switch(string header, bool on) => new() { Header = header, IsOn = on };
        var auto = Switch("Install VLC updates automatically", _state.AutoUpdate);
        var launch = Switch("Open VLC after an update", _state.LaunchAfterUpdate);
        var background = Switch("Notify me about new nightlies in the background", _state.BackgroundCheck);
        var self = Switch("Keep VLC Updater itself up to date", _state.AutoUpdateSelf);
        var ytdlp = Switch("Update yt-dlp on every start (if installed)", _state.YtDlpAutoUpdate);
        var winget = Switch("Ask about winget app upgrades on start", _state.WingetCheck);

        (string Title, string Text, ToggleSwitch[] Switches)[] pages =
        [
            ("Welcome to VLC Updater", "A few quick choices. Everything can be changed later in Settings.", []),
            ("VLC updates", "How should new nightlies be handled?", [auto, launch, background]),
            ("Extras", "Optional tools. winget is off unless you turn it on.", [self, ytdlp, winget]),
            ("All set", "Press Finish to save and check for the latest VLC nightly.", [])
        ];

        var page = 0;
        var panel = new StackPanel { Spacing = 12, MinWidth = 380 };
        var dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot, Content = panel,
            CloseButtonText = "Skip setup", DefaultButton = ContentDialogButton.Primary
        };
        void Show()
        {
            var p = pages[page];
            dialog.Title = p.Title;
            panel.Children.Clear();
            panel.Children.Add(new TextBlock { Text = $"Step {page + 1} of {pages.Length}. {p.Text}", TextWrapping = TextWrapping.Wrap });
            foreach (var s in p.Switches) panel.Children.Add(s);
            dialog.PrimaryButtonText = page == pages.Length - 1 ? "Finish" : "Next";
            dialog.SecondaryButtonText = page > 0 ? "Back" : "";
        }
        dialog.PrimaryButtonClick += (_, e) => { if (page < pages.Length - 1) { e.Cancel = true; page++; Show(); } };
        dialog.SecondaryButtonClick += (_, e) => { e.Cancel = true; page--; Show(); };
        Show();
        var finished = await ShowDialogAsync(dialog) == ContentDialogResult.Primary;

        _state.SetupDone = true;
        var backgroundChanged = finished && background.IsOn != _state.BackgroundCheck;
        if (finished)
        {
            _state.AutoUpdate = auto.IsOn;
            _state.LaunchAfterUpdate = launch.IsOn;
            _state.BackgroundCheck = background.IsOn;
            _state.AutoUpdateSelf = self.IsOn;
            _state.YtDlpAutoUpdate = ytdlp.IsOn;
            _state.WingetCheck = winget.IsOn;
        }
        StateStore.Save(_state);
        Settings.Load(_state);
        ToolsTab.Load(_state);
        if (backgroundChanged) await ApplyBackgroundSwitchAsync(_state.BackgroundCheck);
    }
}
