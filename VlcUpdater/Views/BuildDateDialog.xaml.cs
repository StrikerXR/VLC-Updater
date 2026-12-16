using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

/// <summary>Asks for the build date shown in VLC's About box. <see cref="Matched"/> is the nightly it points to, or null.</summary>
namespace VlcUpdater.Views;

public sealed partial class BuildDateDialog : ContentDialog
{
    private readonly IReadOnlyList<string> _folders;

    public string? Matched { get; private set; }
    public event EventHandler? OpenVlcRequested;

    public BuildDateDialog(XamlRoot root, IReadOnlyList<string> folders)
    {
        InitializeComponent();
        XamlRoot = root;
        _folders = folders;
        DefaultButton = ContentDialogButton.Primary;

        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "vlc-about-example.png");
            if (File.Exists(path)) Example.Source = new BitmapImage(new Uri(path));
        }
        catch { /* the picture is a help only */ }
    }

    private void Input_TextChanged(object sender, TextChangedEventArgs e)
    {
        var ok = BuildDate.TryParse(Input.Text, out var when, out var hasTime);
        Matched = ok ? BuildDate.Match(_folders, when, hasTime) : null;
        IsPrimaryButtonEnabled = ok;
        ResultText.Text = !ok ? (Input.Text.Length == 0 ? "" : Strings.DateNotRead)
            : Matched is null ? Strings.DateNoMatch
            : Strings.DateMatch(Matched);
    }

    private void OpenVlc_Click(object sender, RoutedEventArgs e) => OpenVlcRequested?.Invoke(this, EventArgs.Empty);
}
