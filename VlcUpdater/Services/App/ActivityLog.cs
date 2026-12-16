using System.Text.Json;

namespace VlcUpdater.Services;

/// <summary>One line of the activity log: when a status line settled, and what it said.</summary>
public sealed class ActivityEntry
{
    public DateTime When { get; set; }
    public string Title { get; set; } = "";
    public string? Detail { get; set; }
}

/// <summary>
/// The activity log: the last few settled status lines (up to date, installed, a problem), newest first, in
/// activity.json next to state.json. It keeps problems visible after the window was closed. Shown in the Builds tab
/// (Views/BuildsPanel.xaml.cs). Lines come from MainWindow.Activity.cs; the list size is AppConfig.ActivityKeep.
/// </summary>
public static class ActivityLog
{
    private static readonly string FilePath = Path.Combine(StateStore.Dir, "activity.json");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static List<ActivityEntry> Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<List<ActivityEntry>>(File.ReadAllText(FilePath)) ?? new();
        }
        catch { /* corrupt file -> start again */ }
        return new();
    }

    /// <summary>Adds an entry on top and returns the whole log. Repeating the newest line only moves its time on.</summary>
    public static List<ActivityEntry> Add(string title, string? detail)
    {
        var list = Load();
        if (list.Count > 0 && list[0].Title == title && list[0].Detail == detail)
            list[0].When = DateTime.Now;
        else
            list.Insert(0, new ActivityEntry { When = DateTime.Now, Title = title, Detail = detail });

        if (list.Count > AppConfig.ActivityKeep)
            list.RemoveRange(AppConfig.ActivityKeep, list.Count - AppConfig.ActivityKeep);

        Save(list);
        return list;
    }

    /// <summary>Empties the log (the "Clear activity" link) and returns the empty list.</summary>
    public static List<ActivityEntry> Clear()
    {
        var empty = new List<ActivityEntry>();
        Save(empty);
        return empty;
    }

    private static void Save(List<ActivityEntry> list)
    {
        try
        {
            Directory.CreateDirectory(StateStore.Dir);
            // Write-then-swap, like state.json, so a crash mid-write can't leave a half-written file.
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(list, Json));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch { /* non-fatal */ }
    }
}
