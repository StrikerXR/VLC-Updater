using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace VlcUpdater.Services;

public sealed record BuildInfo(string Folder, string ExeName, string ExeUrl, string ShaUrl, string? Hash, VlcArch Arch);

public enum InstallStage { UsingCache, Downloading, Verifying }

public sealed partial class UpdateService
{
    // Channel names live in AppConfig.Channels. Candidates are tried in order; the first that lists builds wins.
    private const string Root = AppConfig.NightlyRoot;
    private static IReadOnlyDictionary<VlcArch, string[]> Channels => AppConfig.Channels;

    // Compiled at build time (no start-up cost, trim-safe).
    [GeneratedRegex(@"-([0-9a-f]{7,40})\.exe$", RegexOptions.IgnoreCase)]
    private static partial Regex ExeHashRegex();

    [GeneratedRegex(@"href=""(\d{8}-\d{4})/""")]
    private static partial Regex FolderRegex();

    [GeneratedRegex(@"href=""(vlc-[^""/]+\.exe)""")]
    private static partial Regex ExeLinkRegex();

    private string? _baseUrl;
    private VlcArch _baseArch;

    /// <summary>Which architecture's channel to talk to. Set before listing.</summary>
    public VlcArch Arch { get; set; } = ArchInfo.Native;

    private string BaseUrl =>
        _baseUrl is not null && _baseArch == Arch ? _baseUrl : $"{Root}{Channels[Arch][0]}/";

    /// <summary>"…-win64-1a2b3c4d.exe" -> "1a2b3c4d" (the git commit the build was made from).</summary>
    public static string? HashFromExeName(string exeName)
    {
        var m = ExeHashRegex().Match(exeName);
        return m.Success ? m.Groups[1].Value.ToLowerInvariant() : null;
    }

    /// <summary>Build folders never change once their installer is listed, so each is only looked up once.</summary>
    private static readonly ConcurrentDictionary<string, BuildInfo> Resolved = new();

    /// <summary>All dated build folders, newest first (e.g. 20261021-0426).</summary>
    public async Task<List<string>> ListFoldersAsync(CancellationToken ct)
    {
        var arch = Arch;
        Exception? last = null;
        foreach (var channel in Channels[arch])
        {
            var url = $"{Root}{channel}/";
            try
            {
                var html = await Net.GetTextAsync(url, ct).ConfigureAwait(false);
                var folders = FolderRegex().Matches(html).Select(m => m.Groups[1].Value).Distinct().ToList();
                if (folders.Count == 0) continue;
                folders.Sort((x, y) => string.CompareOrdinal(y, x));

                (_baseUrl, _baseArch) = (url, arch);
                return folders;
            }
            catch (HttpRequestException ex) when (ex.StatusCode is not null)
            {
                last = ex; // this channel doesn't exist (404 etc.): try the next candidate
            }
            // no status code = network problem, which would hit every channel too: let it surface as-is
        }
        throw new InvalidOperationException(
            $"Couldn't find a {arch.Label()} nightly channel on artifacts.videolan.org.", last);
    }

    /// <summary>
    /// The .exe installer inside one build folder, or null if it isn't there (yet). Network and server errors
    /// throw, so a hiccup is never mistaken for "no build" and answered with an older one.
    /// </summary>
    public async Task<BuildInfo?> ResolveAsync(string folder, CancellationToken ct)
    {
        var arch = Arch;
        var folderUrl = $"{BaseUrl}{folder}/";
        if (Resolved.TryGetValue(folderUrl, out var known)) return known;

        string page;
        try { page = await Net.GetTextAsync(folderUrl, ct).ConfigureAwait(false); }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden) { return null; }

        var exe = ExeLinkRegex().Matches(page)
            .Select(m => m.Groups[1].Value)
            .FirstOrDefault(n => !n.Contains("debug", StringComparison.OrdinalIgnoreCase));
        if (exe is null) return null;

        return Resolved[folderUrl] =
            new BuildInfo(folder, exe, folderUrl + exe, folderUrl + "SHA512SUM", HashFromExeName(exe), arch);
    }

    /// <summary>Newest build that actually has an .exe (the very newest may still be uploading).</summary>
    public async Task<BuildInfo> GetLatestAsync(IEnumerable<string> folders, CancellationToken ct)
    {
        foreach (var folder in folders.Take(AppConfig.LatestProbe))
        {
            if (await ResolveAsync(folder, ct).ConfigureAwait(false) is { } build) return build;
        }
        throw new InvalidOperationException($"Couldn't find a {Arch.Label()} nightly build with an .exe installer.");
    }

    /// <summary>
    /// Returns a verified installer on disk: from the cache if it's still intact, otherwise downloaded (resuming
    /// any partial file) and checked against VideoLAN's SHA512SUM. The hash is worked out while downloading,
    /// and the checksum list is fetched at the same time. A corrupt download is retried once from scratch.
    /// </summary>
    public async Task<string> EnsureInstallerAsync(
        BuildInfo build, IProgress<DownloadProgress> progress, IProgress<InstallStage> stage, CancellationToken ct)
    {
        var path = InstallerCache.PathFor(build);

        if (File.Exists(path))
        {
            stage.Report(InstallStage.UsingCache);
            if (await IsCacheGoodAsync(path, build, ct).ConfigureAwait(false))
            {
                InstallerCache.Touch(path);
                return path;
            }
            InstallerCache.Delete(path);
        }

        if (string.IsNullOrEmpty(build.ExeUrl))
            throw new InvalidOperationException("That build isn't cached and there's no download link for it.");

        InstallerCache.EnsureSpace(build.Arch);

        var expected = ExpectedHashAsync(build, ct);
        _ = expected.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted); // awaited below

        for (var attempt = 1; ; attempt++)
        {
            stage.Report(InstallStage.Downloading);
            var actual = await Downloader
                .DownloadAsync(build.ExeUrl, path, HashAlgorithmName.SHA512, progress, ct).ConfigureAwait(false);

            stage.Report(InstallStage.Verifying);
            if (actual.Equals(await expected.ConfigureAwait(false), StringComparison.OrdinalIgnoreCase))
            {
                InstallerCache.MarkVerified(path, actual);
                return path;
            }

            InstallerCache.Delete(path); // a resumed .part can carry bad bytes: go again from zero, once
            if (attempt == 2) throw new InvalidDataException("SHA512 mismatch, the download is corrupt. Not installing.");
        }
    }

    /// <summary>
    /// Hashes a cached installer once and compares it with the checksum saved beside it. As administrator there is
    /// no UAC prompt and the cache is writable by any program, so VideoLAN's checksum is checked too (offline, the
    /// saved one has to do). A file with no saved checksum is checked online instead of downloaded again.
    /// </summary>
    private static async Task<bool> IsCacheGoodAsync(string path, BuildInfo build, CancellationToken ct)
    {
        if (await InstallerCache.HashAsync(path, ct).ConfigureAwait(false) is not { } actual) return false;

        var saved = await InstallerCache.SavedHashAsync(path, ct).ConfigureAwait(false);
        if (saved is not null && !actual.Equals(saved, StringComparison.OrdinalIgnoreCase)) return false;
        if (saved is not null && (!Elevation.IsElevated || string.IsNullOrEmpty(build.ShaUrl))) return true;
        if (string.IsNullOrEmpty(build.ShaUrl)) return false;

        try
        {
            if (!actual.Equals(await ExpectedHashAsync(build, ct).ConfigureAwait(false), StringComparison.OrdinalIgnoreCase))
                return false;
            InstallerCache.MarkVerified(path, actual);
            return true;
        }
        catch (HttpRequestException) { return saved is not null; }
    }

    private static async Task<string> ExpectedHashAsync(BuildInfo build, CancellationToken ct) =>
        Net.FindChecksum(await Net.GetTextAsync(build.ShaUrl, ct).ConfigureAwait(false), build.ExeName)
        ?? throw new InvalidOperationException("SHA512SUM has no entry for the installer.");

    /// <summary>NSIS silent install over the existing install. Never uninstalls, so %APPDATA%\vlc is untouched.</summary>
    public static async Task<int> InstallAsync(string installerPath)
    {
        var psi = new ProcessStartInfo(installerPath, "/S")
        {
            UseShellExecute = true,
            Verb = "runas" // one UAC prompt; the app itself stays unelevated
        };
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Couldn't start the installer.");
        await p.WaitForExitAsync().ConfigureAwait(false);
        return p.ExitCode;
    }
}
