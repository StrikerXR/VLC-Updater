using VlcUpdater.Services;
using VlcUpdater.Views;

/// <summary>The "Administrator tools" card in Settings. The work itself is in Services/AdminTools.cs.</summary>
namespace VlcUpdater;

public sealed partial class MainWindow
{
    private async Task RebuildPluginCacheAsync()
    {
        if (!Elevation.IsElevated) return;
        if (VlcProcess.IsRunning())
        {
            Status.Set(Strings.VlcRunningTitle, Strings.CloseVlcFirst, Phase.Warn);
            return;
        }
        Status.Set(Strings.RebuildingCache, null, Phase.Working);
        await AdminTools.RebuildPluginCacheAsync(Ct);
        Status.Set(Strings.CacheRebuilt, null, Phase.Good);
    }
}
