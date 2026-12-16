using System.Text.RegularExpressions;

namespace VlcUpdater.Services;

/// <summary>
/// Groups the Changes tab's commits by area. VLC commit titles start with the area they touch ("qt: fix crash" gives
/// "qt"); a title without such a prefix goes under "Other". Pure logic, no UI. Adjust the pattern here.
/// </summary>
public static class CommitGroups
{
    private static readonly Regex AreaPrefix = new(@"^([A-Za-z0-9_./+\-]{1,24}):", RegexOptions.Compiled);

    /// <summary>The lower-case area of a commit, or "" when its title has none.</summary>
    public static string AreaOf(CommitInfo c) =>
        AreaPrefix.Match(c.Title) is { Success: true } m ? m.Groups[1].Value.ToLowerInvariant() : "";

    /// <summary>Biggest area first, "Other" last. Commits keep their order (newest first) inside each area.</summary>
    public static List<(string Area, List<CommitInfo> Commits)> Group(IEnumerable<CommitInfo> commits) =>
        commits.GroupBy(AreaOf)
            .Select(g => (Area: g.Key, Commits: g.ToList()))
            .OrderBy(g => g.Area.Length == 0)
            .ThenByDescending(g => g.Commits.Count)
            .ThenBy(g => g.Area, StringComparer.Ordinal)
            .ToList();
}
