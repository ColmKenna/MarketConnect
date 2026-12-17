using System.ComponentModel.DataAnnotations;

namespace MarketConnect.Domain;

public enum ReportSubjectKind { Listing = 0, Profile = 1, Conversation = 2 }

public enum ReportReason
{
    UnsafeOrProhibited = 0,
    Misleading = 1,
    HarassmentOrAbuse = 2,
    SpamOrScam = 3,
    Other = 4
}

public enum ModerationSeverity
{
    Unassigned = 0,
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public enum ModerationCaseState
{
    Open = 0,
    Escalated = 1,
    Dismissed = 2,
    UpheldRemoved = 3,
    UpheldSoftRemoved = 4,
    UpheldWarned = 5,
    UpheldSuspended = 6,
    PendingResubmissionReview = 7,
    ResubmissionApproved = 8
}

public sealed class ModerationCase
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public ReportSubjectKind SubjectKind { get; set; }
    public Guid SubjectId { get; set; }
    public Guid SubjectOwnerId { get; set; }
    public ModerationCaseState State { get; set; } = ModerationCaseState.Open;
    public ModerationSeverity Severity { get; set; } = ModerationSeverity.Unassigned;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public string? ClaimedBy { get; set; }
    public Guid? ClaimToken { get; set; }
    public DateTimeOffset? ClaimUntil { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public string? ResolvedBy { get; set; }
    [MaxLength(500)] public string? ResolutionReason { get; set; }
    [MaxLength(500)] public string? EscalationNote { get; set; }
    public DateTimeOffset? RetainUntilUtc { get; set; }
    public List<ModerationReport> Reports { get; set; } = [];
}

public sealed class ModerationReport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CaseId { get; set; }
    public Guid ReporterProfileId { get; set; }
    public ReportReason Reason { get; set; }
    [MaxLength(1000)] public string? Detail { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
}

public sealed class ModerationWarning
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CaseId { get; set; }
    public Guid MemberProfileId { get; set; }
    public required string IssuedBy { get; set; }
    [MaxLength(500)] public required string Reason { get; set; }
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset RetainUntilUtc { get; set; }
}

public sealed class ModeratorGrant
{
    public required string StaffId { get; set; }
}

public sealed class MemberSuspension
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MemberProfileId { get; set; }
    public Guid? CaseId { get; set; }
    public required string SuspendedBy { get; set; }
    [MaxLength(500)] public required string Reason { get; set; }
    public DateTimeOffset SuspendedAt { get; set; }
    public DateTimeOffset? ReinstatedAt { get; set; }
    public string? ReinstatedBy { get; set; }
    [MaxLength(500)] public string? ReinstatementNote { get; set; }
    public DateTimeOffset RetainUntilUtc { get; set; }
}

public sealed class ModerationAudit
{
    public long Id { get; set; }
    public DateTimeOffset At { get; set; }
    public required string Actor { get; set; }
    [MaxLength(100)] public required string Action { get; set; }
    public Guid? CaseId { get; set; }
    public Guid? TargetProfileId { get; set; }
    [MaxLength(500)] public string? Detail { get; set; }
}

public sealed class ModerationOptions
{
    public const string SectionName = "Moderation";
    public int CaseRetentionYears { get; set; } = 7;
    public int SuspensionRetentionYears { get; set; } = 7;
    public string SupportContactUrl { get; set; } = "mailto:support@marketconnect.local";
}
