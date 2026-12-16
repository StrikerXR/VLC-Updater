using System.Text.RegularExpressions;

namespace VlcUpdater.Services;

public enum IntentKind { None, Open, Update, Skip, Snooze }

/// <summary>
/// What a notification button asked for. The toast's buttons start this exe with a link like
/// "vlcupdater:update", "vlcupdater:skip?build=20261021-0426" or
/// "vlcupdater:snooze?build=20261021-0426" (registered by Services/Toast.cs).
/// Anything can open such a link, so it is treated as untrusted: only the known actions are accepted, and the build
/// name must look exactly like a nightly folder. "Update" does nothing that opening the app wouldn't do anyway
/// (same checks, same verified installer, same prompts).
/// </summary>
public sealed record LaunchIntent(IntentKind Kind, string? Build = null)
{
    public static readonly LaunchIntent None = new(IntentKind.None);

    /// <summary>Set once by App at startup; MainWindow reads it.</summary>
    public static LaunchIntent Current { get; set; } = None;

    private static readonly Regex BuildName = new(@"^\d{8}-\d{4}$", RegexOptions.Compiled);

    public static LaunchIntent Parse(IEnumerable<string> args)
    {
        var prefix = AppConfig.Protocol + ":";
        foreach (var raw in args.Skip(1)) // the first argument is the exe itself
        {
            if (!raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;

            var rest = raw[prefix.Length..].TrimStart('/');
            var q = rest.IndexOf('?');
            var action = (q < 0 ? rest : rest[..q]).Trim('/').ToLowerInvariant();
            var build = q < 0 ? null : QueryValue(rest[(q + 1)..], "build");

            return action switch
            {
                "update" => new LaunchIntent(IntentKind.Update),
                "skip" when build is not null && BuildName.IsMatch(build) => new LaunchIntent(IntentKind.Skip, build),
                "snooze" when build is not null && BuildName.IsMatch(build) => new LaunchIntent(IntentKind.Snooze, build),
                "open" => new LaunchIntent(IntentKind.Open),
                _ => new LaunchIntent(IntentKind.Open) // unknown link: just open the app, do nothing else
            };
        }
        return None;
    }

    private static string? QueryValue(string query, string key)
    {
        foreach (var pair in query.TrimEnd('/').Split('&'))
        {
            var i = pair.IndexOf('=');
            if (i > 0 && pair[..i].Equals(key, StringComparison.OrdinalIgnoreCase)) return Uri.UnescapeDataString(pair[(i + 1)..]);
        }
        return null;
    }

    /// <summary>
    /// "Skip this build" pressed on a notification while no window is open: remember it, and say so in a small
    /// notification. Only a build newer than the installed one can be skipped. Returns true if it was recorded.
    /// </summary>
    public static bool ApplySkip(string build)
    {
        var state = StateStore.Load();
        if (state.InstalledBuild is null || string.CompareOrdinal(build, state.InstalledBuild) <= 0) return false;

        state.SkippedBuild = build;
        StateStore.Save(state);
        Toast.Show("vlc-skip", "vlc", Strings.SkippedFromToastTitle, Strings.SkippedFromToast(build));
        return true;
    }

    /// <summary>
    /// "Remind me later" pressed on a notification: stay quiet for <see cref="AppConfig.BackgroundSnooze"/>.
    /// The build is only used to tell a stale notification (already installed) from a real one.
    /// </summary>
    public static bool ApplySnooze(string build)
    {
        var state = StateStore.Load();
        if (state.InstalledBuild is null || string.CompareOrdinal(build, state.InstalledBuild) <= 0) return false;

        var until = DateTime.Now.Add(AppConfig.BackgroundSnooze);
        state.BackgroundSnoozeUntil = until;
        state.LastNotifiedBuild = null; // a newer nightly still gets through
        StateStore.Save(state);
        Toast.Show("vlc-snooze", "vlc", Strings.SnoozedTitle, Strings.SnoozedDetail(until));
        return true;
    }
}
