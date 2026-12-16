using System.Net;

namespace VlcUpdater.Services;

/// <summary>The shared HTTP clients, small-text fetching, checksum lists and the running app's version.</summary>
public static class Net
{
    /// <summary>MAJOR.MINOR, plus PATCH only when it isn't zero (27.1, 27.1.1).</summary>
    public static readonly Version CurrentVersion =
        Normalize(typeof(Net).Assembly.GetName().Version ?? new Version(0, 0));

    /// <summary>For pages and APIs: compressed, HTTP/2 when the server offers it.</summary>
    public static readonly HttpClient Http = Create(DecompressionMethods.All);

    /// <summary>For installers: never compressed, so sizes and resume offsets match the file on disk.</summary>
    public static readonly HttpClient Files = Create(DecompressionMethods.None);

    /// <summary>Makes 27.1 and 27.1.0 the same version. Every version that gets compared goes through here.</summary>
    public static Version Normalize(Version v) =>
        v.Build > 0 ? new Version(v.Major, v.Minor, v.Build) : new Version(v.Major, v.Minor);

    /// <summary>A small GET with one quick retry. A timeout surfaces as HttpRequestException, not as a cancel.</summary>
    public static async Task<string> GetTextAsync(string url, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { return await Http.GetStringAsync(url, ct).ConfigureAwait(false); }
            catch (HttpRequestException ex) when (attempt == 1 && (ex.StatusCode is null || (int)ex.StatusCode >= 500))
            {
                await Task.Delay(500, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
            {
                throw new HttpRequestException("The server took too long to answer.", ex);
            }
        }
    }

    /// <summary>The hash listed for exactly this file in a SHA256SUMS / SHA512SUM list, or null.</summary>
    public static string? FindChecksum(string list, string fileName)
    {
        foreach (var line in list.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 &&
                Path.GetFileName(parts[1].TrimStart('*')).Equals(fileName, StringComparison.OrdinalIgnoreCase))
                return parts[0];
        }
        return null;
    }

    private static HttpClient Create(DecompressionMethods compression)
    {
        var c = new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = compression,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5), // the app can stay open for days: pick up DNS changes
        })
        {
            Timeout = AppConfig.HttpTimeout,
            DefaultRequestVersion = HttpVersion.Version20,
        };
        c.DefaultRequestHeaders.UserAgent.ParseAdd($"VlcUpdater/{CurrentVersion}");
        return c;
    }
}
