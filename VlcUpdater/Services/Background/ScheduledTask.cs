using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Text;

namespace VlcUpdater.Services;

/// <summary>
/// The one per-user scheduled task behind the optional background check: no admin rights, hidden window, starts at
/// sign-in and then every few hours, and is skipped while the PC is offline. The XML lives here so the triggers and
/// battery settings can be changed in one place; the name comes from AppConfig.TaskName (installer.iss removes the
/// same name on uninstall) and the arguments from BackgroundCheck.Flag.
/// </summary>
public static class ScheduledTask
{
    /// <summary>Creates or replaces the task. Throws if Windows refuses, so the caller can report it.</summary>
    public static void Create(string name, string exePath, string arguments, TimeSpan every)
    {
        var user = SecurityElement.Escape(WindowsIdentity.GetCurrent().Name);
        var exe = SecurityElement.Escape($"\"{exePath}\"");
        var args = SecurityElement.Escape(arguments);
        var hours = Math.Max(1, (int)Math.Round(every.TotalHours));

        // A few minutes of jitter so every PC running the updater doesn't ask VideoLAN at the same second.
        var start = DateTime.Now.AddMinutes(Random.Shared.Next(1, AppConfig.BackgroundJitterMinutes + 1))
            .ToString("yyyy-MM-dd'T'HH:mm:ss");

        var xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>Checks for a newer VLC nightly (and updater) and shows a notification. Made by VLC Updater; removed when you turn the option off or uninstall.</Description>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{user}</UserId>
                  <Delay>PT2M</Delay>
                </LogonTrigger>
                <TimeTrigger>
                  <Repetition>
                    <Interval>PT{hours}H</Interval>
                  </Repetition>
                  <StartBoundary>{start}</StartBoundary>
                  <Enabled>true</Enabled>
                </TimeTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{user}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>LeastPrivilege</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <StartWhenAvailable>true</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>true</RunOnlyIfNetworkAvailable>
                <Enabled>true</Enabled>
                <Hidden>true</Hidden>
                <ExecutionTimeLimit>PT{AppConfig.BackgroundTaskMinutes}M</ExecutionTimeLimit>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>{exe}</Command>
                  <Arguments>{args}</Arguments>
                </Exec>
              </Actions>
            </Task>
            """;

        var file = Path.Combine(Path.GetTempPath(), $"vlcnu-task-{Guid.NewGuid():N}.xml");
        try
        {
            File.WriteAllText(file, xml, Encoding.Unicode); // schtasks wants UTF-16
            var (code, output) = Run($"/Create /TN \"{name}\" /XML \"{file}\" /F");
            if (code != 0)
                throw new InvalidOperationException($"Windows wouldn't create the scheduled task: {output}".Trim());
        }
        finally
        {
            try { File.Delete(file); } catch { }
        }
    }

    /// <summary>Deletes the task. Does nothing if it doesn't exist.</summary>
    public static void Delete(string name)
    {
        try { Run($"/Delete /TN \"{name}\" /F"); } catch { /* nothing there: fine */ }
    }

    private static (int Code, string Output) Run(string args)
    {
        var psi = new ProcessStartInfo("schtasks.exe", args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Couldn't start schtasks.exe.");
        var output = p.StandardOutput.ReadToEndAsync();
        var error = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(20_000))
        {
            try { p.Kill(); } catch { }
            throw new TimeoutException("schtasks.exe didn't answer.");
        }
        return (p.ExitCode, (output.Result + " " + error.Result).Trim());
    }
}
