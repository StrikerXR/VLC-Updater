using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using VlcUpdater.Services;

namespace VlcUpdater.Views;

/// <summary>
/// Reads/writes AppState for every setting. To add a setting: AppState property + a ToggleRow (or a picker) in the
/// .xaml + two lines here (load it, save it). Views stay dumb: this class never touches the scheduler, the network
/// or another view — it raises an event and MainWindow does the work.
/// </summary>
public sealed partial class SettingsPanel : UserControl
{
    private AppState _state = new();
    private bool _loading;
    private readonly List<Button> _accentButtons = new();
    private readonly Dictionary<string, Border> _accentRings = new(StringComparer.OrdinalIgnoreCase);

    public event EventHandler? RecheckRequested;
    public event EventHandler<string>? AccentChanged;
    public event EventHandler? WhatsNewRequested;
    /// <summary>The "installers to keep" choice changed: the cache should be trimmed now.</summary>
    public event EventHandler? CacheKeepChanged;
    /// <summary>The "keep on top" switch was flipped by the user.</summary>
    public event EventHandler<bool>? AlwaysOnTopChanged;
    /// <summary>The check interval changed (hours).</summary>
    public event EventHandler<int>? CheckIntervalChanged;
    /// <summary>"Reset settings" was pressed (MainWindow asks first and does the work).</summary>
    public event EventHandler? ResetRequested;

    /// <summary>The background switch was flipped: MainWindow creates or removes the scheduled task.</summary>
    public event EventHandler<bool>? BackgroundChanged;
    /// <summary>A new background interval was picked: MainWindow rebuilds the task with it.</summary>
    public event EventHandler<int>? BackgroundIntervalChanged;
    /// <summary>"Run a check now" was pressed.</summary>
    public event EventHandler? BackgroundCheckNowRequested;

    public event EventHandler? HighlightChanged;
    public event EventHandler? RebuildCacheRequested;

    public SettingsPanel()
    {
        InitializeComponent();

        AutoRow.Toggled += (_, _) => Save(s => s.AutoUpdate = AutoRow.IsOn);
        LaunchRow.Toggled += (_, _) => Save(s => s.LaunchAfterUpdate = LaunchRow.IsOn);
        WaitRow.Toggled += (_, _) => Save(s => s.WaitForVlc = WaitRow.IsOn);
        SelfRow.Toggled += (_, _) => Save(s => s.AutoUpdateSelf = SelfRow.IsOn);
        WhatsNewRow.Toggled += (_, _) => Save(s => s.ShowWhatsNew = WhatsNewRow.IsOn);
        PreRow.Toggled += (_, _) =>
        {
            Save(s => s.AllowPreRelease = PreRow.IsOn);
            RecheckRequested?.Invoke(this, EventArgs.Empty); // changes which updater version counts as "newest"
        };
        HighlightRow.Toggled += (_, _) =>
        {
            Save(s => s.HighlightChanges = HighlightRow.IsOn);
            HighlightChanged?.Invoke(this, EventArgs.Empty);
        };
        Admin.RemoveShortcutChanged += (_, on) => Save(s => s.RemoveVlcShortcut = on);
        Admin.RebuildCacheRequested += (_, _) => RebuildCacheRequested?.Invoke(this, EventArgs.Empty);
        TopRow.Toggled += (_, _) =>
        {
            Save(s => s.AlwaysOnTop = TopRow.IsOn);
            AlwaysOnTopChanged?.Invoke(this, TopRow.IsOn);
        };
        BgRow.Toggled += (_, _) =>
        {
            if (_loading) return;
            Save(s => s.BackgroundCheck = BgRow.IsOn);
            BgOptions.Visibility = BgRow.IsOn ? Visibility.Visible : Visibility.Collapsed;
            BackgroundChanged?.Invoke(this, BgRow.IsOn);
        };
    }

    public void Load(AppState state)
    {
        _state = state;
        _loading = true;
        AutoRow.IsOn = state.AutoUpdate;
        LaunchRow.IsOn = state.LaunchAfterUpdate;
        WaitRow.IsOn = state.WaitForVlc;
        SelfRow.IsOn = state.AutoUpdateSelf;
        PreRow.IsOn = state.AllowPreRelease;
        WhatsNewRow.IsOn = state.ShowWhatsNew;
        TopRow.IsOn = state.AlwaysOnTop;
        HighlightRow.IsOn = state.HighlightChanges;
        Admin.Load(Elevation.IsElevated, state.RemoveVlcShortcut);
        BuildIntervalPicker();
        BuildArchPicker();
        BuildAccentRow();
        BuildCachePicker();
        BuildPausePicker();
        BuildBackgroundPicker();
        ReloadBackground();
        _loading = false;

        ModeText.Text = Portable.IsPortable ? Strings.PortableNote : Strings.InstalledNote;
        RepoLink.NavigateUri = new Uri(AppConfig.RepoUrl);
        ReleasesLink.NavigateUri = new Uri(AppConfig.RepoUrl + "/releases");
    }

    /// <summary>Disables the controls while an action runs.</summary>
    public void SetBusy(bool busy)
    {
        ArchPicker.IsEnabled = !busy;
        CachePicker.IsEnabled = !busy;
        PausePicker.IsEnabled = !busy;
        IntervalPicker.IsEnabled = !busy;
        ResetLink.IsEnabled = !busy;
        Admin.SetBusy(busy);
        foreach (var b in _accentButtons) b.IsEnabled = !busy;
        SetBackgroundBusy(busy);
    }

    private void ResetLink_Click(object sender, RoutedEventArgs e) => ResetRequested?.Invoke(this, EventArgs.Empty);

    // ---------- check interval ----------

    private void BuildIntervalPicker()
    {
        IntervalPicker.Items.Clear();
        foreach (var h in AppConfig.AutoCheckChoices)
            IntervalPicker.Items.Add(new ComboBoxItem { Content = Strings.AutoCheckChoice(h), Tag = h });

        var items = IntervalPicker.Items.OfType<ComboBoxItem>().ToList();
        IntervalPicker.SelectedItem = items.FirstOrDefault(i => (int)i.Tag >= _state.AutoCheckHours) ?? items.Last();
    }

    private void IntervalPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || IntervalPicker.SelectedItem is not ComboBoxItem { Tag: int h }) return;
        if (_state.AutoCheckHours == h) return;
        Save(s => s.AutoCheckHours = h);
        CheckIntervalChanged?.Invoke(this, h);
    }

    private void WhatsNewLink_Click(object sender, RoutedEventArgs e) => WhatsNewRequested?.Invoke(this, EventArgs.Empty);
    private void Save(Action<AppState> change)
    {
        if (_loading) return;
        change(_state);
        StateStore.Save(_state);
    }

    // ---------- pause automatic installs ----------

    private static string PauseHint(AppState s) =>
        s.IsAutoUpdatePaused() && s.AutoUpdatePausedUntil is { } until ? Strings.PausedUntil(until) : Strings.PauseOffHint;

    private void BuildPausePicker()
    {
        PausePicker.Items.Clear();
        PausePicker.Items.Add(new ComboBoxItem { Content = Strings.PauseOff, Tag = 0 });
        foreach (var d in AppConfig.PauseChoiceDays)
            PausePicker.Items.Add(new ComboBoxItem { Content = Strings.PauseChoice(d), Tag = d });

        // Still paused: select the shortest choice that covers the time left (rounded up).
        var items = PausePicker.Items.OfType<ComboBoxItem>().ToList();
        var daysLeft = _state.IsAutoUpdatePaused() && _state.AutoUpdatePausedUntil is { } until
            ? (int)Math.Ceiling((until - DateTime.Now).TotalDays)
            : 0;
        PausePicker.SelectedItem = daysLeft <= 0 ? items[0] : items.FirstOrDefault(i => (int)i.Tag >= daysLeft) ?? items[^1];
        PauseHintText.Text = PauseHint(_state);
    }

    private void PausePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || PausePicker.SelectedItem is not ComboBoxItem { Tag: int days }) return;
        Save(s => s.AutoUpdatePausedUntil = days > 0 ? DateTime.Now.AddDays(days) : null);
        PauseHintText.Text = PauseHint(_state);
    }

    /// <summary>Called when a pause ran out while the window was open, so the picker goes back to "Not paused".</summary>
    public void RefreshPause()
    {
        _loading = true;
        BuildPausePicker();
        _loading = false;
    }

    // ---------- accent color (a row of swatches, built from ThemeService.Options) ----------

    private void BuildAccentRow()
    {
        AccentRow.Children.Clear();
        _accentButtons.Clear();
        _accentRings.Clear();

        foreach (var opt in ThemeService.Options)
        {
            var dot = new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(opt.PreviewColor)
            };
            var ring = new Border
            {
                Padding = new Thickness(3),
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(2),
                BorderBrush = new SolidColorBrush(Colors.Transparent),
                Child = dot
            };
            var button = new Button
            {
                Content = ring,
                Padding = new Thickness(0),
                MinWidth = 0,
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(16)
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, opt.Name);

            var key = opt.Key;
            button.Click += (_, _) => ChooseAccent(key);

            _accentRings[key] = ring;
            _accentButtons.Add(button);
            AccentRow.Children.Add(button);
        }

        MarkAccent(_state.AccentColor);
    }

    private void ChooseAccent(string key)
    {
        if (!_loading && !string.Equals(_state.AccentColor, key, StringComparison.OrdinalIgnoreCase))
        {
            Save(s => s.AccentColor = key);
            ThemeService.ApplyAccent(key);
            AccentChanged?.Invoke(this, key);
        }
        MarkAccent(key);
    }

    /// <summary>Puts the ring on the chosen swatch (and on Orange when the saved value isn't one of the options).</summary>
    private void MarkAccent(string key)
    {
        var active = _accentRings.ContainsKey(key) ? key : "orange";
        var brand = (Brush)Application.Current.Resources["VnuBrandBrush"];
        var clear = new SolidColorBrush(Colors.Transparent);
        foreach (var (k, ring) in _accentRings)
            ring.BorderBrush = string.Equals(k, active, StringComparison.OrdinalIgnoreCase) ? brand : clear;
    }

    // ---------- installers kept (offline rollback / undo) ----------

    private void BuildCachePicker()
    {
        CachePicker.Items.Clear();
        foreach (var n in AppConfig.CacheKeepChoices)
            CachePicker.Items.Add(new ComboBoxItem { Content = Strings.CacheKeepChoice(n), Tag = n });

        // A hand-edited value that isn't in the list selects the next larger choice (never silently fewer).
        var want = _state.CacheKeep;
        var items = CachePicker.Items.OfType<ComboBoxItem>().ToList();
        CachePicker.SelectedItem = items.FirstOrDefault(i => (int)i.Tag >= want) ?? items.Last();
    }

    private void CachePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || CachePicker.SelectedItem is not ComboBoxItem { Tag: int n }) return;
        if (_state.CacheKeep == n) return;
        Save(s => s.CacheKeep = n);
        CacheKeepChanged?.Invoke(this, EventArgs.Empty);
    }

    // ---------- VLC build (ARM64 PCs only) ----------

    private void BuildArchPicker()
    {
        ArchCard.Visibility = ArchInfo.Supported.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        ArchPicker.Items.Clear();
        ArchPicker.Items.Add(new ComboBoxItem { Content = Strings.ArchAuto, Tag = "auto" });
        foreach (var a in ArchInfo.Supported)
            ArchPicker.Items.Add(new ComboBoxItem { Content = a.Label(), Tag = a.Key() });

        var want = ArchInfo.ParseKey(_state.ArchOverride)?.Key() ?? "auto";
        ArchPicker.SelectedItem = ArchPicker.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == want)
                                  ?? ArchPicker.Items[0];
    }

    private void ArchPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ArchPicker.SelectedItem is not ComboBoxItem { Tag: string key }) return;
        if (_state.ArchOverride == key) return;
        Save(s => s.ArchOverride = key);
        RecheckRequested?.Invoke(this, EventArgs.Empty); // different channel: look again
    }

    // ---------- optional background check ----------

    private void BuildBackgroundPicker()
    {
        BgIntervalPicker.Items.Clear();
        foreach (var hours in AppConfig.BackgroundIntervalChoices)
            BgIntervalPicker.Items.Add(new ComboBoxItem { Content = Strings.BackgroundEvery(hours), Tag = hours });

        var items = BgIntervalPicker.Items.OfType<ComboBoxItem>().ToList();
        BgIntervalPicker.SelectedItem = items.FirstOrDefault(i => (int)i.Tag == _state.BackgroundEveryHours) ?? items[1];
    }

    private void BgIntervalPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || BgIntervalPicker.SelectedItem is not ComboBoxItem { Tag: int hours }) return;
        if (_state.BackgroundEveryHours == hours) return;
        Save(s => s.BackgroundEveryHours = hours);
        BackgroundIntervalChanged?.Invoke(this, hours);
    }

    private void BgNowLink_Click(object sender, RoutedEventArgs e) => BackgroundCheckNowRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Re-reads the switch and the interval from the state (used after MainWindow changed them).</summary>
    public void ReloadBackground()
    {
        var outer = _loading; // Load() calls this while it is still filling the controls
        _loading = true;
        BgRow.IsOn = _state.BackgroundCheck;
        BgOptions.Visibility = _state.BackgroundCheck ? Visibility.Visible : Visibility.Collapsed;
        var items = BgIntervalPicker.Items.OfType<ComboBoxItem>().ToList();
        BgIntervalPicker.SelectedItem = items.FirstOrDefault(i => (int)i.Tag == _state.BackgroundEveryHours) ?? items[1];
        BgRow.Hint = SelfUpdater.IsInstalledCopy() ? "" : Strings.BackgroundInstalledOnly;
        _loading = outer;

        SetBackgroundBusy(false);
        SetBackgroundStatus(BackgroundCheck.Describe(_state));
    }

    /// <summary>The line under the background switch: when it last ran and what it found.</summary>
    public void SetBackgroundStatus(string text) => BgStatusText.Text = text;

    /// <summary>Greys out the background controls while MainWindow creates/removes the task or runs a check.</summary>
    public void SetBackgroundBusy(bool busy)
    {
        var usable = SelfUpdater.IsInstalledCopy();
        BgRow.IsEnabled = usable && !busy;
        BgIntervalPicker.IsEnabled = usable && !busy;
        BgNowLink.IsEnabled = usable && !busy && _state.BackgroundCheck;
    }
}
