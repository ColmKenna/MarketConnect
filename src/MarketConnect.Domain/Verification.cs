namespace MarketConnect.Domain;

public enum CheckType { Identity, Address }
public enum Outcome { Pending, Approved, Rejected, Withdrawn }
public enum Notice { Submitted, Withdrawn, Approved, Rejected, Moved, Overdue }
public enum ActivityTarget { Verification = 0, Listing = 1, ListingRemoval = 2, ListingResubmit = 3, ReportOutcome = 4, Warning = 5, Reinstatement = 6, Request = 7, Exchange = 8 }

public sealed class VerificationCase
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public CheckType Kind { get; set; }
    public DateTimeOffset Received { get; set; }
    public bool Repeat { get; set; }
    public Outcome State { get; set; }
    public string? Reviewer { get; set; }
    public Guid? Claim { get; set; }
    public DateTimeOffset? Until { get; set; }
    public DateTimeOffset? Closed { get; set; }
    public string? Reason { get; set; }
    public string? Note { get; set; }
    public bool Alerted { get; set; }
}

public sealed class EvidencePage
{
    public Guid CaseId { get; set; }
    public int Position { get; set; }
    public required byte[] Image { get; set; }
}

public sealed class ReviewerGrant
{
    public required string StaffId { get; set; }
}

public sealed class ReviewAudit
{
    public long Id { get; set; }
    public DateTimeOffset At { get; set; }
    public required string Actor { get; set; }
    public required string Action { get; set; }
    public Guid? CaseId { get; set; }
    public CheckType? Kind { get; set; }
}

public sealed class ActivityEntry
{
    public long Id { get; set; }
    public Guid OwnerId { get; set; }
    public Guid? CaseId { get; set; }
    public CheckType Kind { get; set; }
    public Notice Event { get; set; }
    public ActivityTarget Target { get; set; } = ActivityTarget.Verification;
    public Guid? TargetId { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(300)] public string? Summary { get; set; }
    public DateTimeOffset At { get; set; }
    public bool Seen { get; set; }
}

public record Trust(DateTimeOffset? Identity, DateTimeOffset? Address, bool Previous)
{
    public override string ToString()
    {
        List<string> labels = [];
        if (Identity is { } date) labels.Add($"Identity verified · {IrishDate(date)}");
        if (Address is { } grant)
            labels.Add($"{(Previous ? "Verified (previous address)" : "Address verified")} · {IrishDate(grant)}");
        return labels.Count == 0 ? "Not yet verified" : string.Join(" · ", labels);
    }

    private static readonly TimeZoneInfo Ireland = TimeZoneInfo.FindSystemTimeZoneById("Europe/Dublin");

    private static string IrishDate(DateTimeOffset at) =>
        TimeZoneInfo.ConvertTime(at, Ireland).ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
}
