using System.Diagnostics;
using System.Security.Principal;

/// <summary>Is the updater running as administrator, and how to start things WITHOUT those rights. No UI.</summary>
namespace VlcUpdater.Services;

public static class Elevation
{
    public static bool IsElevated { get; } = Read();

    private static bool Read()
    {
        try
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    /// <summary>
    /// Opens a program, folder or web page as the normal user. An elevated updater hands it to Explorer, so VLC and the
    /// browser don't run as administrator (which also breaks drag and drop).
    /// </summary>
    public static void OpenAsUser(string target) =>
        Process.Start(IsElevated
            ? new ProcessStartInfo("explorer.exe", $"\"{target}\"")
            : new ProcessStartInfo(target) { UseShellExecute = true });
}
