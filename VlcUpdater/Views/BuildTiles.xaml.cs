using Microsoft.UI.Xaml.Controls;
using VlcUpdater.Services;

namespace VlcUpdater.Views;

public sealed partial class BuildTiles : UserControl
{
    public BuildTiles() => InitializeComponent();

    public void SetInstalled(string? folder, VlcArch? arch)
    {
        Installed.Value = folder ?? "\u2014";
        _installedSub = Format.Join(Format.Pretty(folder), NoBreak(arch?.Label()));
        Installed.Sub = _installedSub;
    }

    public void SetLatest(BuildInfo? latest)
    {
        if (latest is null) return;
        Latest.Value = latest.Folder;
        Latest.Sub = Format.Join(Format.Pretty(latest.Folder), NoBreak(latest.Arch.Label()));
    }

    private string _installedSub = "";

    /// <summary>Removes the red/green marks and puts the Installed tile's normal second line back.</summary>
    public void ClearHighlight()
    {
        Installed.Value = Installed.Value;
        Latest.Value = Latest.Value;
        Installed.Sub = _installedSub;
    }

    /// <summary>Before an update: red = characters about to go, green = characters coming in.</summary>
    public void ShowPending(string from, string to)
    {
        ClearHighlight();
        Installed.HighlightValue(BuildDiff.Changed(from, to), "VnuRemovedBrush");
        if (Latest.Value == to) Latest.HighlightValue(BuildDiff.Changed(to, from), "VnuAddedBrush");
    }

    /// <summary>Once after an update: green on what is new, and the old name underneath with red on what went.</summary>
    public void ShowUpdated(string from, string to)
    {
        ClearHighlight();
        Installed.HighlightValue(BuildDiff.Changed(to, from), "VnuAddedBrush");
        Installed.Sub = Strings.WasPrefix + from;
        Installed.HighlightSub(BuildDiff.Changed(from, to), Strings.WasPrefix.Length, "VnuRemovedBrush");
    }

    /// <summary>value: "47", "0" or "\u2014"; caption: the muted line under it.</summary>
    public void SetBehind(string value, string caption)
    {
        Behind.Value = value;
        Behind.Sub = caption;
    }

    /// <summary>A non-breaking hyphen on screen only, so "64-bit" never wraps to "64-" / "bit" in a narrow tile.</summary>
    private static string? NoBreak(string? label) => label?.Replace("-", "\u2011");
}
