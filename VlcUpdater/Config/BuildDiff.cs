/// <summary>Which characters of a build name differ from another (both "yyyyMMdd-HHmm"). Pure, no UI.</summary>
namespace VlcUpdater;

public static class BuildDiff
{
    /// <summary>Runs (start, length) of <paramref name="text"/> that differ from <paramref name="other"/> at the same position.</summary>
    public static List<(int Start, int Length)> Changed(string text, string other)
    {
        var runs = new List<(int Start, int Length)>();
        for (var i = 0; i < text.Length; i++)
        {
            if (i < other.Length && text[i] == other[i]) continue;
            if (runs.Count > 0 && runs[^1].Start + runs[^1].Length == i)
                runs[^1] = (runs[^1].Start, runs[^1].Length + 1);
            else
                runs.Add((i, 1));
        }
        return runs;
    }
}
