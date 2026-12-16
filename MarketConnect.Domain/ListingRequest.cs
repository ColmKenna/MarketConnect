using System.ComponentModel.DataAnnotations;

namespace MarketConnect.Domain;

// Accepted is reserved for M7, when acceptance opens the private exchange.
public enum RequestState { Open = 0, Declined = 1, Expired = 2, Closed = 3, Accepted = 4 }

public enum RequestCloseCause { ListingUnavailable = 0, SeekerSuspended = 1, SharerSuspended = 2 }

public sealed class ListingRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ListingId { get; set; }
    public Guid SeekerId { get; set; }
    public Guid SharerId { get; set; }
    [MaxLength(RequestRules.PurposeMaxLength)] public required string Purpose { get; set; }
    public DateOnly From { get; set; }
    public DateOnly? Until { get; set; }
    public int WindowDays { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? NudgedAt { get; set; }
    public int Extensions { get; set; }
    public RequestState State { get; set; }
    public RequestCloseCause? CloseCause { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    // The listing version the Seeker composed against, so edits made while composing are detected.
    public Guid ListingVersion { get; set; }
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}

// Product rules agreed for M6 (D-08). They don't vary by environment, so they aren't options.
public static class RequestRules
{
    public const int PurposeMinLength = 10;
    public const int PurposeMaxLength = 500;
    public const int DefaultWindowDays = 7;
    public const int LatestStartDays = 90;
    public static readonly TimeSpan NudgeLead = TimeSpan.FromHours(24);
    public static readonly TimeSpan Extension = TimeSpan.FromDays(7);
    public static IReadOnlyList<int> WindowDays { get; } = [3, 7, 14, 30];

    // The Seeker may keep a request open only in its last 24 hours, the same window as the nudge.
    public static bool InKeepOpenWindow(DateTimeOffset expiresAt, DateTimeOffset now) =>
        expiresAt > now && expiresAt - now <= NudgeLead;
}
