using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;

namespace VlcUpdater.Views;

/// <summary>One stat card. Clicking it copies the value (a build name) to the clipboard and says so for a moment.</summary>
public sealed partial class Tile : UserControl
{
    public Tile()
    {
        InitializeComponent();
        Tapped += Tile_Tapped;
    }

    /// <summary>Small caps label above the value. Set from XAML: &lt;v:Tile Label="INSTALLED" /&gt;.</summary>
    public string Label { get => LabelText.Text; set => LabelText.Text = value; }
    /// <summary>Segoe Fluent Icons glyph in the chip. Set from XAML: Glyph="&amp;#xE74C;".</summary>
    public string Glyph { get => GlyphIcon.Glyph; set => GlyphIcon.Glyph = value; }
    public string Value { get => ValueText.Text; set { ValueText.TextHighlighters.Clear(); ValueText.Text = value; } }
    public string Sub { get => SubText.Text; set { SubText.TextHighlighters.Clear(); SubText.Text = value; } }

    /// <summary>Paints runs of the value with a token brush (red for gone, green for new). Copying still gives plain text.</summary>
    public void HighlightValue(IEnumerable<(int Start, int Length)> runs, string brushKey) => Paint(ValueText, runs, 0, brushKey);

    /// <summary>Same for the muted line; <paramref name="offset"/> is where the build name starts in it.</summary>
    public void HighlightSub(IEnumerable<(int Start, int Length)> runs, int offset, string brushKey) => Paint(SubText, runs, offset, brushKey);

    private static void Paint(TextBlock block, IEnumerable<(int Start, int Length)> runs, int offset, string brushKey)
    {
        var mark = new TextHighlighter
        {
            Background = (Brush)Application.Current.Resources[brushKey],
            Foreground = (Brush)Application.Current.Resources["VnuHighlightTextBrush"]
        };
        foreach (var (start, length) in runs)
            mark.Ranges.Add(new TextRange { StartIndex = start + offset, Length = length });
        block.TextHighlighters.Add(mark);
    }

    // Hover: the card stroke picks up the accent, so a tile reads as something you can press. Clearing the local
    // value puts the style's own card stroke back, which follows light/dark on its own.
    private void Surface_PointerEntered(object sender, PointerRoutedEventArgs e) =>
        Surface.BorderBrush = (Brush)Application.Current.Resources["VnuBrandBrush"];

    private void Surface_PointerExited(object sender, PointerRoutedEventArgs e) =>
        Surface.ClearValue(Border.BorderBrushProperty);

    private async void Tile_Tapped(object sender, TappedRoutedEventArgs e)
    {
        var text = ValueText.Text;
        if (string.IsNullOrWhiteSpace(text) || text == "\u2014") return;
        try
        {
            var package = new DataPackage();
            package.SetText(text);
            Clipboard.SetContent(package);
        }
        catch { return; /* clipboard busy: say nothing */ }

        var old = SubText.Text;
        var marks = SubText.TextHighlighters.ToList();
        Sub = Strings.Copied;
        await Task.Delay(1500);
        if (SubText.Text != Strings.Copied) return;
        Sub = old;
        foreach (var m in marks) SubText.TextHighlighters.Add(m);
    }
}
