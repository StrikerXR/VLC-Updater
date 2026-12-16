using System.Runtime.InteropServices;

namespace VlcUpdater.Services;

/// <summary>Only one updater window at a time. A second launch just brings the first one to the front.</summary>
public static class SingleInstance
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? className, string windowName);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);

    private const int SW_RESTORE = 9;
    private static Mutex? _mutex; // held for the life of the process; Windows releases it when we exit

    /// <summary>Waits a moment so a self-update relaunch isn't blocked by the old process that is still closing.</summary>
    public static bool TryAcquire()
    {
        try
        {
            _mutex = new Mutex(false, @"Local\VlcUpdater.SingleInstance");
            return _mutex.WaitOne(TimeSpan.FromSeconds(3));
        }
        catch (AbandonedMutexException) { return true; }
        catch (UnauthorizedAccessException) { return false; } // a copy running as administrator holds it
    }

    /// <summary>True if another updater window is open right now (doesn't wait, doesn't take the lock).</summary>
    public static bool IsRunning()
    {
        try
        {
            if (!Mutex.TryOpenExisting(@"Local\VlcUpdater.SingleInstance", out var m)) return false;
            m.Dispose();
            return true;
        }
        catch (UnauthorizedAccessException) { return true; }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBox(IntPtr owner, string text, string caption, uint type);

    /// <summary>"Run as administrator" while a normal copy is open: say so, or the admin tools would silently not appear.</summary>
    public static void ExplainAlreadyOpen() => MessageBox(IntPtr.Zero, Strings.CloseOtherFirst, AppConfig.AppName, 0x40);

    /// <summary>Finds the already-open window (by its title, set from AppConfig.AppName) and shows it.</summary>
    public static void FocusExisting()
    {
        var hwnd = FindWindow(null, AppConfig.AppName);
        if (hwnd == IntPtr.Zero) return;
        ShowWindow(hwnd, SW_RESTORE);
        SetForegroundWindow(hwnd);
    }
}
