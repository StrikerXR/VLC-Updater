namespace VlcUpdater.Services;

/// <summary>
/// GitHub is rate-limiting us (60 checks an hour for an anonymous client). <see cref="ResetAt"/> is when it lifts,
/// so the UI can say "try again after 15:30" instead of a generic failure.
/// </summary>
public sealed class RateLimitedException : Exception
{
    public DateTimeOffset ResetAt { get; }

    public RateLimitedException(DateTimeOffset resetAt)
        : base($"GitHub's rate limit is reached until {resetAt.ToLocalTime():t}. Try again then.")
        => ResetAt = resetAt;
}
