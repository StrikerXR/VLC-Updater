using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace VlcUpdater.Views;

/// <summary>
/// The "a newer updater is ready" card. MainWindow owns the decision (install, open the download page, ask later);
/// this view only shows text and raises the three events.
/// </summary>
public sealed partial class UpdateBanner : UserControl
{
    /// <summary>The main button: install the update (installed copy) or open the download page (portable).</summary>
    public event EventHandler? UpdateRequested;
    /// <summary>"What's new": show the release notes without installing anything.</summary>
    public event EventHandler? NotesRequested;
    /// <summary>"Later": hide the card for now.</summary>
    public event EventHandler? LaterRequested;

    public UpdateBanner() => InitializeComponent();

    /// <summary>A newer version: headline, one meta line, the main button and (optionally) the notes link.</summary>
    public void ShowUpdate(string title, string detail, string primary, bool showNotes)
    {
        ChipIcon.Glyph = Icons.Tag;
        TitleText.Text = title;
        DetailText.Text = detail;
        UpdateButton.Content = primary;
        UpdateButton.Visibility = Visibility.Visible;
        NotesLink.Content = Strings.SelfBannerNotes;
        NotesLink.Visibility = showNotes ? Visibility.Visible : Visibility.Collapsed;
        LaterButton.Content = Strings.LaterDismiss;
        LaterButton.Visibility = Visibility.Visible;
        Surface.Visibility = Visibility.Visible;
    }

    /// <summary>A failure or a rate limit: headline, real reason, and a button that just puts the card away.</summary>
    public void ShowNotice(string title, string detail, string dismiss)
    {
        ChipIcon.Glyph = Icons.Warn;
        TitleText.Text = title;
        DetailText.Text = detail;
        UpdateButton.Visibility = Visibility.Collapsed;
        NotesLink.Visibility = Visibility.Collapsed;
        LaterButton.Content = dismiss;
        LaterButton.Visibility = Visibility.Visible;
        Surface.Visibility = Visibility.Visible;
    }

    public void Hide() => Surface.Visibility = Visibility.Collapsed;

    public void SetBusy(bool busy)
    {
        UpdateButton.IsEnabled = !busy;
        LaterButton.IsEnabled = !busy;
        NotesLink.IsEnabled = !busy;
    }

    private void UpdateButton_Click(object sender, RoutedEventArgs e) => UpdateRequested?.Invoke(this, EventArgs.Empty);
    private void NotesLink_Click(object sender, RoutedEventArgs e) => NotesRequested?.Invoke(this, EventArgs.Empty);
    private void LaterButton_Click(object sender, RoutedEventArgs e) => LaterRequested?.Invoke(this, EventArgs.Empty);
}
