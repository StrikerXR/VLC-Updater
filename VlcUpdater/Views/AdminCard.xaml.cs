using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

/// <summary>Dumb view: shows the admin extras, raises events. MainWindow and SettingsPanel decide what they do.</summary>
namespace VlcUpdater.Views;

public sealed partial class AdminCard : UserControl
{
    public event EventHandler<bool>? RemoveShortcutChanged;
    public event EventHandler? RebuildCacheRequested;

    public AdminCard()
    {
        InitializeComponent();
        ShortcutRow.Toggled += (_, _) => RemoveShortcutChanged?.Invoke(this, ShortcutRow.IsOn);
    }

    public void Load(bool elevated, bool removeShortcut)
    {
        Card.Visibility = elevated ? Visibility.Visible : Visibility.Collapsed;
        HintText.Visibility = elevated ? Visibility.Collapsed : Visibility.Visible;
        ShortcutRow.IsOn = removeShortcut;
    }

    public void SetBusy(bool busy) => CacheButton.IsEnabled = !busy;

    private void CacheButton_Click(object sender, RoutedEventArgs e) => RebuildCacheRequested?.Invoke(this, EventArgs.Empty);
}
