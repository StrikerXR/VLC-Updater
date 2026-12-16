using System.Runtime.InteropServices;
using Path = System.IO.Path;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;

namespace VlcUpdater;

/// <summary>Window look and size: title bar, OLED black background, icon and logo, start size. Sizes live in AppConfig.</summary>
public sealed partial class MainWindow
{
    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    private static bool IsSnowSeason => DateTime.Now is { Month: 12, Day: >= 15 } or { Month: 1, Day: 1 };

    /// <summary>Light snow, December 15 to January 1. Never takes clicks; off when Windows animations are off.</summary>
    private void StartSnow()
    {
        if (!IsSnowSeason || !new Windows.UI.ViewManagement.UISettings().AnimationsEnabled) return;
        var sky = new Canvas { IsHitTestVisible = false };
        Grid.SetRowSpan(sky, 2);
        Root.Children.Add(sky);
        for (var i = 0; i < 36; i++)
        {
            var size = 2 + Random.Shared.NextDouble() * 3;
            var x = Random.Shared.NextDouble();
            var move = new TranslateTransform();
            var flake = new Ellipse
            {
                Width = size, Height = size, Opacity = 0.2 + Random.Shared.NextDouble() * 0.35,
                Fill = new SolidColorBrush(Colors.White), RenderTransform = move
            };
            Canvas.SetTop(flake, -10);
            sky.Children.Add(flake);
            sky.SizeChanged += (_, e) => Canvas.SetLeft(flake, x * e.NewSize.Width);
            var fall = new DoubleAnimation
            {
                From = 0, To = 1400, RepeatBehavior = RepeatBehavior.Forever,
                Duration = TimeSpan.FromSeconds(16 + Random.Shared.NextDouble() * 14),
                BeginTime = TimeSpan.FromSeconds(Random.Shared.NextDouble() * 18)
            };
            Storyboard.SetTarget(fall, move);
            Storyboard.SetTargetProperty(fall, "Y");
            var story = new Storyboard();
            story.Children.Add(fall);
            story.Begin();
        }
    }

    private void SetupWindow()
    {
        // No classic title bar: our own header is the drag region, only the native min/close buttons remain.
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarArea);

        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            var tb = AppWindow.TitleBar;
            tb.ButtonBackgroundColor = Colors.Transparent;
            tb.ButtonInactiveBackgroundColor = Colors.Transparent;
            // Dark app on a black window: say so explicitly, whatever light or dark mode Windows itself is in.
            tb.ButtonForegroundColor = TokenColor("VnuCaptionForegroundColor");
            tb.ButtonHoverForegroundColor = TokenColor("VnuCaptionForegroundColor");
            tb.ButtonPressedForegroundColor = TokenColor("VnuCaptionForegroundColor");
            tb.ButtonInactiveForegroundColor = TokenColor("VnuCaptionInactiveForegroundColor");
            tb.ButtonHoverBackgroundColor = TokenColor("VnuCaptionHoverColor");
            tb.ButtonPressedBackgroundColor = TokenColor("VnuCaptionPressedColor");
        }

        if (AppWindow.Presenter is OverlappedPresenter p) p.IsMaximizable = false; // resizable, but no maximize

        var assets = Path.Combine(AppContext.BaseDirectory, "Assets");
        var icon = Path.Combine(assets, "app.ico");
        try { AppWindow.SetIcon(icon); } catch { }

        // The same artwork, as a PNG, in our own title bar.
        try
        {
            var logo = Path.Combine(assets, "app-logo.png");
            if (File.Exists(logo)) LogoImage.Source = new BitmapImage(new Uri(logo));
        }
        catch { }

        // Size in DIPs -> pixels (never bigger than the screen), then center on the current display.
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var scale = GetDpiForWindow(hwnd) / 96.0;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        int w = Math.Min(_state.WindowW ?? (int)(AppConfig.WindowWidth * scale), area.Width - 40);
        int h = Math.Min(_state.WindowH ?? (int)(AppConfig.WindowHeight * scale), area.Height - 40);
        AppWindow.Resize(new SizeInt32(w, h));
        // Last position if we have one, otherwise centered; always kept on screen.
        int px = Math.Clamp(_state.WindowX ?? area.X + (area.Width - w) / 2, area.X, area.X + area.Width - w);
        int py = Math.Clamp(_state.WindowY ?? area.Y + (area.Height - h) / 2, area.Y, area.Y + area.Height - h);
        AppWindow.Move(new PointInt32(px, py));
    }

    private static Windows.UI.Color TokenColor(string key) => (Windows.UI.Color)Application.Current.Resources[key];
}
