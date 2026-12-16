using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32;

namespace VlcUpdater.Services;

/// <param name="Notes">The changelog text of the release (already cut at the end marker).</param>
/// <param name="PageUrl">The release page on GitHub (the download link for portable copies).</param>
/// <param name="Tag">The release tag as published, e.g. "v6.1.0".</param>
/// <param name="PublishedAt">When the release was published (shown in the update banner).</param>
/// <param name="SizeBytes">Size of the setup for THIS CPU type, or 0 if GitHub didn't say.</param>
public sealed record SelfUpdateInfo(Version Version, string InstallerName, string InstallerUrl, string Sha256, bool PreRelease,
    string Notes = "", string PageUrl = "", string Tag = "", DateTimeOffset? PublishedAt = null, long SizeBytes = 0);

/// <summary>
/// Updates this app from its own GitHub Releases. Each release carries one setup per CPU type plus a
/// SHA256SUMS.txt; we pick the one that matches the running build, verify it, then hand over to the installer.
///
/// Normal mode asks GitHub for "latest" (stable releases only).
/// Pre-release mode (AppState.AllowPreRelease) lists recent releases and takes the HIGHEST VERSION, whether or
/// not GitHub flags it as a pre-release. Drafts are always ignored.
///
/// The setup is kept between runs in %TEMP%\VlcUpdater\self, so a background pre-download (or a second try
/// after "Later") reuses it instead of downloading again — <see cref="DownloadAsync"/> checks the hash first.
/// </summary>
public static class SelfUpdater
{
    private const string Api = "https://api.github.com/repos/" + AppConfig.Repo + "/releases";

    private static string TempDir => Path.Combine(Path.GetTempPath(), "VlcUpdater", "self");

    /// <summary>
    /// True only when this copy is the one the installer put on disk. A copy run from a build folder or
    /// debugger must never overwrite the installed app.
    /// </summary>
    public static bool IsInstalledCopy()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(AppConfig.UninstallKey);
            if (key?.GetValue("Inno Setup: App Path") is not string appPath) return false;

            static string Norm(string p) => Path.GetFullPath(p).TrimEnd('\\', '/');
            return string.Equals(Norm(appPath), Norm(AppContext.BaseDirectory), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    /// <summary>Returns the newer release for this CPU type, or null if we're current / nothing usable is published.</summary>
    public static async Task<SelfUpdateInfo?> CheckAsync(bool allowPreRelease, CancellationToken ct)
    {
        var url = allowPreRelease ? $"{Api}?per_page={AppConfig.ReleasesToScan}" : $"{Api}/latest";
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Accept.ParseAdd("application/vnd.github+json");

        using var resp = await Net.Http.SendAsync(req, ct).ConfigureAwait(false);
        if (resp.StatusCode == HttpStatusCode.NotFound) return null; // no releases yet
        if (IsRateLimited(resp)) throw new RateLimitedException(ResetAt(resp));
        resp.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
        var releases = doc.RootElement.ValueKind == JsonValueKind.Array
            ? doc.RootElement.EnumerateArray().ToList()
            : new List<JsonElement> { doc.RootElement };

        // Newest version first. The first one that is newer than us AND has a usable setup wins.
        var ranked = releases
            .Where(r => !Flag(r, "draft"))
            .Select(r => (Release: r, Version: ParseTag(r)))
            .Where(x => x.Version is not null)
            .OrderByDescending(x => x.Version)
            .ToList();

        foreach (var (release, version) in ranked)
        {
            if (version! <= Net.CurrentVersion) return null; // nothing newer than what's running
            var info = await ReadReleaseAsync(release, version!, ct).ConfigureAwait(false);
            if (info is not null) return info;               // else try the next newest (e.g. ARM64 setup missing)
        }
        return null;
    }

    /// <summary>GitHub answers 403/429 with "x-ratelimit-remaining: 0" when the hourly budget is gone.</summary>
    private static bool IsRateLimited(HttpResponseMessage r)
    {
        if (r.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)) return false;
        return r.Headers.TryGetValues("x-ratelimit-remaining", out var v) && v.FirstOrDefault()?.Trim() == "0";
    }

    private static DateTimeOffset ResetAt(HttpResponseMessage r)
    {
        if (r.Headers.TryGetValues("x-ratelimit-reset", out var v) && long.TryParse(v.FirstOrDefault(), out var unix))
        {
            try { return DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime(); }
            catch { /* absurd value: fall through */ }
        }
        return DateTimeOffset.Now.AddHours(1);
    }

    private static string Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    private static bool Flag(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    private static long Number(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) ? n : 0;

    /// <summary>"v3.1.0" or "v3.1.0-beta.2" -> 3.1.0</summary>
    private static Version? ParseTag(JsonElement release)
    {
        var tag = release.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
        tag = tag.TrimStart('v', 'V');
        var cut = tag.IndexOfAny(new[] { '-', '+' });
        if (cut >= 0) tag = tag[..cut];
        return Version.TryParse(tag, out var v) ? v : null;
    }

    /// <summary>An ISO-8601 timestamp from GitHub ("2026-11-30T18:02:11Z"), or null.</summary>
    private static DateTimeOffset? Stamp(JsonElement release) =>
        DateTimeOffset.TryParse(Text(release, "published_at"), out var d) ? d : null;

    private static async Task<SelfUpdateInfo?> ReadReleaseAsync(JsonElement release, Version version, CancellationToken ct)
    {
        var arch = ArchInfo.ProcessArch.Key();
        string? exeName = null, exeUrl = null, sumsUrl = null;
        long size = 0;
        foreach (var a in release.GetProperty("assets").EnumerateArray())
        {
            var name = a.GetProperty("name").GetString() ?? "";
            var url = Text(a, "browser_download_url");
            if (url.Length == 0) continue;
            if (name.StartsWith(AppConfig.UpdaterAssetPrefix, StringComparison.OrdinalIgnoreCase) &&
                name.EndsWith($"-{arch}.exe", StringComparison.OrdinalIgnoreCase))
                (exeName, exeUrl, size) = (name, url, Number(a, "size"));
            else if (name.Equals(AppConfig.ChecksumFile, StringComparison.OrdinalIgnoreCase))
                sumsUrl = url;
        }
        if (exeName is null || exeUrl is null || sumsUrl is null) return null;

        // No checksum, no automatic install.
        using var sumsReq = new HttpRequestMessage(HttpMethod.Get, sumsUrl);
        using var sumsResp = await Net.Http.SendAsync(sumsReq, ct).ConfigureAwait(false);
        sumsResp.EnsureSuccessStatusCode();
        var sums = await sumsResp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        var line = sums.Split('\n').FirstOrDefault(l => l.Contains(exeName));
        var sha = line?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim();
        return string.IsNullOrEmpty(sha)
            ? null
            : new SelfUpdateInfo(version, exeName, exeUrl, sha, Flag(release, "prerelease"),
                ReleaseNotes.FromReleaseBody(Text(release, "body")),
                Text(release, "html_url") is { Length: > 0 } page ? page : AppConfig.RepoUrl + "/releases",
                Text(release, "tag_name"), Stamp(release), size);
    }

    /// <summary>The setup for this release if an earlier run (or the background check) already fetched it and it still matches.</summary>
    public static async Task<string?> ReadyPathAsync(SelfUpdateInfo info, CancellationToken ct)
    {
        var path = Path.Combine(TempDir, info.InstallerName);
        try
        {
            if (!File.Exists(path)) return null;
            await using var fs = File.OpenRead(path);
            var actual = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct).ConfigureAwait(false));
            if (actual.Equals(info.Sha256, StringComparison.OrdinalIgnoreCase)) return path;
        }
        catch (OperationCanceledException) { throw; }
        catch { /* unreadable: fall through and drop it */ }

        try { File.Delete(path); } catch { }
        return null;
    }

    /// <summary>Downloads (resuming any partial file) and verifies the setup. Reuses an already verified one.</summary>
    public static async Task<string> DownloadAsync(SelfUpdateInfo info, IProgress<DownloadProgress> progress, CancellationToken ct)
    {
        if (await ReadyPathAsync(info, ct).ConfigureAwait(false) is { } ready)
        {
            var size = new FileInfo(ready).Length;
            progress.Report(new DownloadProgress(size, size, 0)); // already here: the bar fills at once
            return ready;
        }

        var path = Path.Combine(TempDir, info.InstallerName);
        await Downloader.DownloadAsync(info.InstallerUrl, path, progress, ct).ConfigureAwait(false);

        await using var fs = File.OpenRead(path);
        var actual = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct).ConfigureAwait(false));
        await fs.DisposeAsync().ConfigureAwait(false);

        if (!actual.Equals(info.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            try { File.Delete(path); } catch { }
            throw new InvalidDataException("The updater download failed its SHA256 check, so it was not installed.");
        }
        return path;
    }

    /// <summary>
    /// The background check's job: have the verified setup on disk before the user ever says yes, so
    /// "Update and restart" only has to run it. Returns false if it couldn't be fetched.
    /// </summary>
    public static async Task<bool> PrefetchAsync(SelfUpdateInfo info, CancellationToken ct)
    {
        try { await DownloadAsync(info, new Progress<DownloadProgress>(), ct).ConfigureAwait(false); return true; }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return false; }
    }

    /// <summary>
    /// Starts the new setup silently (it shows only a small progress window) and asks it to reopen the app when
    /// done. The caller must exit right after, so the installer can replace the program files.
    /// </summary>
    public static void LaunchInstaller(string path) =>
        Process.Start(new ProcessStartInfo(path, "/SILENT /SP- /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /relaunch=1")
        {
            UseShellExecute = true
        });

    /// <summary>
    /// Tidies %TEMP%\VlcUpdater\self, but keeps a verified setup for a few days: the background check may
    /// have just fetched it, and re-downloading it next launch would be a waste.
    /// </summary>
    public static void CleanupStale()
    {
        try
        {
            if (!Directory.Exists(TempDir)) return;
            foreach (var f in new DirectoryInfo(TempDir).GetFiles())
            {
                var age = DateTime.UtcNow - f.LastWriteTimeUtc;
                // A finished setup is reusable for a week; an abandoned .part is useless after an hour.
                if (age <= (f.Extension == ".part" ? TimeSpan.FromHours(1) : TimeSpan.FromDays(7))) continue;
                try { f.Delete(); } catch { }
            }
        }
        catch { /* temp folder: best-effort */ }
    }
}
