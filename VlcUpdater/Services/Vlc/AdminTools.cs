using System.Diagnostics;

/// <summary>
/// Extras that need administrator rights (shown only when the updater was started with "Run as administrator").
/// No UI. Only ever uses the Program Files copy of VLC: a path from the per-user registry could be set by any
/// program, and must never be run elevated.
/// </summary>
namespace VlcUpdater.Services;

public static class AdminTools
{
    private static string VlcDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "VideoLAN", "VLC");

    /// <summary>Rebuilds VLC's plugin cache (plugins.dat). Fixes slow starts and missing features after an update.</summary>
    public static async Task RebuildPluginCacheAsync(CancellationToken ct)
    {
        var tool = Path.Combine(VlcDir, "vlc-cache-gen.exe");
        if (!File.Exists(tool)) throw new InvalidOperationException(Strings.NoCacheGen);

        var psi = new ProcessStartInfo(tool) { UseShellExecute = false, CreateNoWindow = true };
        psi.ArgumentList.Add(Path.Combine(VlcDir, "plugins"));
        using var p = Process.Start(psi) ?? throw new InvalidOperationException(Strings.NoCacheGen);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(AppConfig.PluginCacheMinutes));
        try { await p.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            try { p.Kill(); } catch { }
            throw;
        }
        if (p.ExitCode != 0) throw new InvalidOperationException(Strings.CacheGenFailed(p.ExitCode));
    }

    /// <summary>Removes the all-users desktop shortcut that VLC's installer puts back on every install.</summary>
    public static void RemoveDesktopShortcut()
    {
        try
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
            File.Delete(Path.Combine(desktop, AppConfig.VlcShortcutName));
        }
        catch { /* not there or locked: not worth failing an update over */ }
    }
}
