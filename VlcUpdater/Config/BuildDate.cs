using System.Globalization;
using System.Text.RegularExpressions;

/// <summary>
/// Turns the date VLC shows in its About box ("Dec  9 2026 04:15:50") into a nightly folder. Pure, no UI.
/// VLC shows when it was COMPILED; the folder is named when the build was PUBLISHED, a little later (both UTC).
/// </summary>
namespace VlcUpdater;

public static class BuildDate
{
    private const string Months = "jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec";

    private static readonly Regex VlcStyle = new(
        $@"\b({Months})[a-z]*\.?\s+(\d{{1,2}}),?\s+(20\d{{2}})(?:\s+(\d{{1,2}}):(\d{{2}})(?::\d{{2}})?)?",
        RegexOptions.IgnoreCase);

    private static readonly Regex IsoStyle = new(@"\b(20\d{2})-(\d{1,2})-(\d{1,2})(?:[ T]+(\d{1,2}):(\d{2}))?");

    /// <summary>Finds a date anywhere in the text, so pasting the whole About line works too.</summary>
    public static bool TryParse(string? text, out DateTime when, out bool hasTime)
    {
        when = default;
        hasTime = false;
        if (string.IsNullOrWhiteSpace(text)) return false;

        int year, month, day;
        Group hour, minute;
        if (VlcStyle.Match(text) is { Success: true } v)
        {
            month = Array.IndexOf(Months.Split('|'), v.Groups[1].Value.ToLowerInvariant()) + 1;
            day = int.Parse(v.Groups[2].Value, CultureInfo.InvariantCulture);
            year = int.Parse(v.Groups[3].Value, CultureInfo.InvariantCulture);
            (hour, minute) = (v.Groups[4], v.Groups[5]);
        }
        else if (IsoStyle.Match(text) is { Success: true } i)
        {
            year = int.Parse(i.Groups[1].Value, CultureInfo.InvariantCulture);
            month = int.Parse(i.Groups[2].Value, CultureInfo.InvariantCulture);
            day = int.Parse(i.Groups[3].Value, CultureInfo.InvariantCulture);
            (hour, minute) = (i.Groups[4], i.Groups[5]);
        }
        else return false;

        if (month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) return false;
        var h = hour.Success ? int.Parse(hour.Value, CultureInfo.InvariantCulture) : 0;
        var m = minute.Success ? int.Parse(minute.Value, CultureInfo.InvariantCulture) : 0;
        if (h > 23 || m > 59) return false;

        when = new DateTime(year, month, day, h, m, 0);
        hasTime = hour.Success;
        return true;
    }

    /// <summary>
    /// The folder that build came from, or null if none fits (then the caller installs the newest).
    /// With a time: the first folder published from 5 minutes before to 4 hours after it.
    /// Date only: the OLDEST folder of that day, so a doubt leads to an update rather than to staying behind.
    /// </summary>
    public static string? Match(IEnumerable<string> folders, DateTime when, bool hasTime)
    {
        var dated = new List<(string Folder, DateTime At)>();
        foreach (var f in folders)
            if (DateTime.TryParseExact(f, "yyyyMMdd-HHmm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
                dated.Add((f, at));

        return dated
            .Where(x => hasTime
                ? x.At >= when.AddMinutes(-5) && x.At <= when.AddHours(4)
                : x.At.Date == when.Date)
            .OrderBy(x => x.At)
            .Select(x => x.Folder)
            .FirstOrDefault();
    }
}
