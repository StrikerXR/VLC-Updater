using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace VlcUpdater.Views;

/// <summary>Headline + detail + progress. MainWindow only ever calls these methods; it never touches the controls.</summary>
public sealed partial class StatusCard : UserControl
{
    private Phase _phase = Phase.Working;

    public event EventHandler? CancelClicked;

    /// <summary>A status line that is not progress (up to date, installed, a problem). The activity log listens to it.</summary>
    public event EventHandler<StatusSettled>? Settled;

    public StatusCard() => InitializeComponent();

    /// <summary>Sets headline, detail line and the icon/color for the phase.</summary>
    public void Set(string title, string? detail, Phase phase)
    {
        _phase = phase;
        TitleText.Text = title;
        SetDetail(detail);
        StatusIcon.Glyph = phase switch
        {
            Phase.Working => Icons.Working,
            Phase.Download => Icons.Download,
            Phase.Good => Icons.Good,
            Phase.Warn => Icons.Warn,
            _ => Icons.Bad
        };
        ApplyPhaseBrushes();
        if (phase is not (Phase.Working or Phase.Download)) Settled?.Invoke(this, new StatusSettled(title, detail, phase));
    }

    public void RefreshTheme() => ApplyPhaseBrushes();

    private void ApplyPhaseBrushes()
    {
        var phaseBrush = (Brush)Application.Current.Resources[$"VnuPhase{_phase}Brush"];
        var tintBrush = (Brush)Application.Current.Resources[$"VnuPhase{_phase}TintBrush"];

        StatusIcon.Foreground = phaseBrush;
        IconBadge.Background = tintBrush;
        IconBadge.BorderBrush = tintBrush;
        Bar.Foreground = (Brush)Application.Current.Resources["VnuBrandBrush"];

        // Soft diagonal wash in the phase color: strongest top-left, gone by three quarters of the way across.
        if (phaseBrush is SolidColorBrush phase)
        {
            var c = phase.Color;
            Wash.Background = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1),
                GradientStops =
                {
                    new GradientStop { Color = Color.FromArgb(0x3C, c.R, c.G, c.B), Offset = 0 },
                    new GradientStop { Color = Color.FromArgb(0x00, c.R, c.G, c.B), Offset = 0.78 }
                }
            };
        }
    }

    public void SetTitle(string title) => TitleText.Text = title;

    public void SetDetail(string? detail)
    {
        DetailText.Text = detail ?? "";
        DetailText.Visibility = string.IsNullOrEmpty(detail) ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Shows/hides the bar (layout stays stable). Indeterminate = "working, no percentage".</summary>
    public void SetBar(bool active, bool indeterminate = true)
    {
        Bar.IsIndeterminate = active && indeterminate;
        if (!active) Bar.Value = 0;
        Bar.Opacity = active ? 1 : 0;
        if (!active || indeterminate) PercentText.Visibility = Visibility.Collapsed;
    }

    /// <summary>How far the download is, shown on the right of the bar ("42%").</summary>
    public void SetPercent(double percent)
    {
        Bar.IsIndeterminate = false;
        Bar.Value = percent;
        PercentText.Text = $"{percent:0}%";
        PercentText.Visibility = Visibility.Visible;
    }

    public void SetIndeterminate()
    {
        Bar.IsIndeterminate = true;
        PercentText.Visibility = Visibility.Collapsed;
    }

    public void SetCancel(bool visible, bool enabled = true)
    {
        CancelButton.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.IsEnabled = enabled;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        CancelButton.IsEnabled = false;
        CancelClicked?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>What <see cref="StatusCard.Settled"/> reports: the headline, the detail line and the phase it was set with.</summary>
public sealed record StatusSettled(string Title, string? Detail, Phase Phase);
