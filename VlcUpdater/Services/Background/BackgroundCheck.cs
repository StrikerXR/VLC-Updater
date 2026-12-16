namespace VlcUpdater.Services;

/// <summary>
/// The optional "check for updates in the background" (OFF by default): the switch and the etiquette.
///   * <see cref="Enable"/>, <see cref="Disable"/> and <see cref="Sync"/> keep exactly one per-user scheduled task
///     (Services/ScheduledTask.cs) and the notification registration (Services/Toast.cs) in line with AppState;
///   * <see cref="IsQuietAt"/>, <see cref="IsSnoozed"/> and <see cref="Describe"/> decide when to stay quiet and what
///     the Settings card says.
/// The run itself (what the task does with --background-check) is Services/BackgroundRun.cs.
///
/// While the option is off, nothing exists: no task, no startup entry, no service. <see cref="Disable"/> removes the
/// task and every key, and installer.iss removes the same names on uninstall.
/// </summary>
public static class BackgroundCheck
{
    public const string Flag = "--background-check";

    private const string TaskName = AppConfig.TaskName;

    public static bool IsBackgroundRun(IEnumerable<string> args) =>
        args.Any(a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));

    private static string ExePath => Environment.ProcessPath
        ?? throw new InvalidOperationException("Couldn't work out where this app is installed.");

    /// <summary>The chosen interval, clamped to a value Settings can show.</summary>
    public static int Interval(AppState state) =>
        AppConfig.BackgroundIntervalChoices.Contains(state.BackgroundEveryHours)
            ? state.BackgroundEveryHours
            : AppConfig.BackgroundEveryHours;

    /// <summary>What the task has to be built with. A different value in AppState means the task is stale.</summary>
    public static string Signature(AppState state)
    {
        try { return $"{Interval(state)}h|{ExePath}|{Net.CurrentVersion}"; }
        catch { return ""; }
    }

    // ---------- turn on / off / keep in line ----------

    /// <summary>Creates the scheduled task and the notification registration. Safe to call repeatedly.</summary>
    public static void Enable(int hours)
    {
        try
        {
            Toast.Register();
            ScheduledTask.Create(TaskName, ExePath, Flag, TimeSpan.FromHours(hours));
        }
        catch
        {
            Disable(); // never leave half of it behind
            throw;
        }
    }

    /// <summary>Removes the scheduled task and every registry key this feature creates. Safe if none exist.</summary>
    public static void Disable()
    {
        ScheduledTask.Delete(TaskName);
        Toast.Unregister();
    }

    /// <summary>
    /// Makes Windows match the switch (off removes any leftover task and keys) and rebuilds the task when the
    /// interval, the install path or the version changed. Returns the signature to store, or null when it is off.
    /// Throws if Windows refuses; nothing else changes in that case.
    /// </summary>
    public static string? Sync(AppState state)
    {
        if (!state.BackgroundCheck)
        {
            Disable();
            return null;
        }

        var want = Signature(state);
        if (state.BackgroundTaskSignature == want)
        {
            Toast.Register(); // cheap, and repairs keys removed by a cleaner or a Windows update
            return want;
        }

        Enable(Interval(state));
        return want;
    }

    // ---------- the etiquette ----------

    /// <summary>True between <see cref="AppConfig.BackgroundQuietFrom"/> and <see cref="AppConfig.BackgroundQuietTo"/>.</summary>
    public static bool IsQuietNow() => IsQuietAt(DateTime.Now);

    public static bool IsQuietAt(DateTime now)
    {
        int from = AppConfig.BackgroundQuietFrom, to = AppConfig.BackgroundQuietTo;
        return from > to ? now.Hour >= from || now.Hour < to : now.Hour >= from && now.Hour < to;
    }

    public static bool IsSnoozed(AppState state) =>
        state.BackgroundSnoozeUntil is { } until && until > DateTime.Now;

    /// <summary>Short lines for the Settings card: when it last ran, and whether a reminder is pending.</summary>
    public static string Describe(AppState state)
    {
        if (!state.BackgroundCheck) return Strings.BackgroundOff;
        var lines = new List<string>
        {
            state.LastBackgroundRun is { } when
                ? Strings.BackgroundLastRun(when, state.LastBackgroundResult)
                : Strings.BackgroundNeverRan
        };
        if (IsSnoozed(state)) lines.Add(Strings.SnoozedDetail(state.BackgroundSnoozeUntil!.Value));
        return string.Join("\n", lines);
    }
}
