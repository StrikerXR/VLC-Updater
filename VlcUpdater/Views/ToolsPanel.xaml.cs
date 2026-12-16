using Microsoft.UI.Xaml.Controls;
using VlcUpdater.Services;

namespace VlcUpdater.Views;

public sealed partial class ToolsPanel : UserControl
{
    private AppState _state = new();
    private bool _quiet;

    public event EventHandler? YtDlpNowRequested;
    public event EventHandler? WingetNowRequested;
    public event EventHandler? SetupRequested;
    public event EventHandler<string>? ChannelRequested;

    public ToolsPanel()
    {
        InitializeComponent();
        YtDlpRow.Toggled += (_, _) => { _state.YtDlpAutoUpdate = YtDlpRow.IsOn; StateStore.Save(_state); };
        WingetRow.Toggled += (_, _) => { _state.WingetCheck = WingetRow.IsOn; StateStore.Save(_state); };
        YtDlpNow.Click += (_, _) => YtDlpNowRequested?.Invoke(this, EventArgs.Empty);
        WingetNow.Click += (_, _) => WingetNowRequested?.Invoke(this, EventArgs.Empty);
        SetupLink.Click += (_, _) => SetupRequested?.Invoke(this, EventArgs.Empty);
        Unhide.Click += (_, _) => { _state.HiddenWingetIds.Clear(); StateStore.Save(_state); Load(_state); };
    }

    public void Load(AppState state)
    {
        _state = state;
        YtDlpRow.IsOn = state.YtDlpAutoUpdate;
        WingetRow.IsOn = state.WingetCheck;
        Unhide.IsEnabled = state.HiddenWingetIds.Count > 0;
    }

    public void SetYtDlp(string? version) =>
        YtDlpRow.Hint = version is null ? "yt-dlp wasn't found, so this is inactive." : $"Installed: {version}";

    /// <summary>One entry per channel with its latest version; the installed channel is selected.</summary>
    public void SetChannels(IReadOnlyList<(string Name, string Latest)> channels, string? current)
    {
        _quiet = true;
        ChannelPicker.Items.Clear();
        foreach (var (name, latest) in channels)
        {
            var item = new ComboBoxItem { Content = $"{name}  ·  latest {latest}", Tag = name };
            ChannelPicker.Items.Add(item);
            if (name == current) ChannelPicker.SelectedItem = item;
        }
        _quiet = false;
    }

    private void Channel_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_quiet && ChannelPicker.SelectedItem is ComboBoxItem { Tag: string name }) ChannelRequested?.Invoke(this, name);
    }
}
