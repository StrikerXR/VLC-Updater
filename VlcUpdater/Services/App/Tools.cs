using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace VlcUpdater.Services;

/// <summary>Runs the optional command line tools: yt-dlp and winget.</summary>
public static class Tools
{
    /// <summary>Null when the program is missing or takes too long.</summary>
    private static async Task<(int Code, string Out)?> RunAsync(string exe, string args, int seconds, CancellationToken ct)
    {
        var info = new ProcessStartInfo(exe, args)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        try
        {
            using var p = Process.Start(info)!;
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(seconds));
            var output = p.StandardOutput.ReadToEndAsync();
            var error = p.StandardError.ReadToEndAsync();
            try { await p.WaitForExitAsync(limit.Token); }
            catch (OperationCanceledException) { try { p.Kill(true); } catch { } return null; }
            return (p.ExitCode, await output + "\n" + await error);
        }
        catch (System.ComponentModel.Win32Exception) { return null; } // not found
    }

    public static async Task<string?> YtDlpVersionAsync(CancellationToken ct) =>
        await RunAsync("yt-dlp", "--version", 30, ct) is { Code: 0 } r ? r.Out.Trim() : null;

    /// <summary>Runs yt-dlp -U. Returns a banner message, or null when it was already up to date.</summary>
    public static async Task<(bool Ok, string Text)?> YtDlpUpdateAsync(CancellationToken ct)
    {
        var before = await YtDlpVersionAsync(ct);
        if (before is null) return null;
        var r = await RunAsync("yt-dlp", "-U", 180, ct);
        if (r is not { Code: 0 or 100 })
        {
            var last = r?.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault();
            return (false, last ?? "The update timed out.");
        }
        var after = Regex.Match(r.Value.Out, @"Updated yt-dlp to (\S+)").Groups[1].Value;
        if (after.Length == 0) return null;
        var from = Regex.Match(r.Value.Out, @"Current version: (\S+)").Groups[1].Value;
        return (true, $"Updated from {(from.Length > 0 ? from : before)} to {after}");
    }

    private static readonly (string Name, string Repo)[] Channels =
        [("stable", "yt-dlp/yt-dlp"), ("nightly", "yt-dlp/yt-dlp-nightly-builds"), ("master", "yt-dlp/yt-dlp-master-builds")];

    /// <summary>Latest release tag of each channel, read from GitHub.</summary>
    public static async Task<List<(string Name, string Latest)>> YtDlpChannelsAsync(CancellationToken ct)
    {
        var tasks = Channels.Select(async c =>
        {
            try
            {
                using var doc = JsonDocument.Parse(await Net.Http.GetStringAsync($"https://api.github.com/repos/{c.Repo}/releases/latest", ct));
                return (c.Name, doc.RootElement.GetProperty("tag_name").GetString() ?? "unknown");
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException) { return (c.Name, "unavailable"); }
        });
        return (await Task.WhenAll(tasks)).ToList();
    }

    /// <summary>The installed channel, from yt-dlp's verbose header. Null when it doesn't say.</summary>
    public static async Task<string?> YtDlpChannelAsync(CancellationToken ct)
    {
        var r = await RunAsync("yt-dlp", "--ignore-config -v", 30, ct);
        var m = Regex.Match(r?.Out ?? "", @"yt-dlp version (stable|nightly|master)@");
        return m.Success ? m.Groups[1].Value : null;
    }

    /// <summary>Moves to the latest build of another channel.</summary>
    public static async Task<(bool Ok, string Text)> YtDlpSwitchAsync(string channel, CancellationToken ct)
    {
        var r = await RunAsync("yt-dlp", $"--update-to {channel}@latest", 180, ct);
        if (r is { Code: 0 or 100 }) return (true, $"Now on {channel} {await YtDlpVersionAsync(ct)}");
        var last = r?.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault();
        return (false, last ?? "The switch timed out.");
    }

    public sealed record Upgrade(string Name, string Id);

    /// <summary>Upgrades: the ones we could read. Unreadable: winget showed a table we couldn't parse.</summary>
    public static async Task<(List<Upgrade> Upgrades, bool Unreadable)> WingetListAsync(CancellationToken ct)
    {
        var list = new List<Upgrade>();
        var r = await RunAsync("winget", "upgrade --accept-source-agreements --disable-interactivity", 120, ct);
        if (r is null) return (list, false);
        var lines = r.Value.Out.Split('\n').Select(l => l.TrimEnd('\r').Split('\r')[^1]).ToList();
        var dash = lines.FindIndex(l => l.StartsWith("-----"));
        if (dash < 1) return (list, false);
        var cols = Regex.Matches(lines[dash - 1], @"\S+");
        if (cols.Count is < 4 or > 5) return (list, true);
        int id = cols[1].Index, version = cols[2].Index;
        foreach (var line in lines.Skip(dash + 1))
        {
            if (line.Length <= version) break;
            var value = line[id..version].Trim();
            // Truncated or misaligned ids are dropped: only safe characters ever reach a command line.
            if (Regex.IsMatch(value, @"^[A-Za-z0-9][A-Za-z0-9._+\-]*$")) list.Add(new(line[..id].Trim(), value));
        }
        return (list, list.Count == 0);
    }

    /// <summary>Opens a visible console so progress and admin prompts can be seen. Null = upgrade all.</summary>
    public static void WingetUpgrade(IReadOnlyList<string>? ids)
    {
        const string flags = " --accept-source-agreements --accept-package-agreements";
        var command = ids is null
            ? "winget upgrade --all" + flags
            : string.Join(" & ", ids.Select(i => $"winget upgrade --id {i} -e{flags}"));
        Process.Start(new ProcessStartInfo("cmd.exe", "/k " + command) { UseShellExecute = true });
    }
}
