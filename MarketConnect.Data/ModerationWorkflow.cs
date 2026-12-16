using System.Data;
using MarketConnect.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

public sealed class ModerationWorkflow(MarketConnectDbContext db, TimeProvider time)
{
    public DateTimeOffset Now => time.GetUtcNow();

    private Task<T> Atomic<T>(Func<Task<T>> work) => db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
    {
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var result = await work();
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return result;
    });

    private void Audit(string actor, string action, Guid? caseId = null, Guid? targetProfileId = null, string? detail = null) =>
        db.Add(new ModerationAudit
        {
            At = Now,
            Actor = actor,
            Action = action,
            CaseId = caseId,
            TargetProfileId = targetProfileId,
            Detail = detail
        });

    public Task<bool> IsModeratorAsync(string actor) =>
        string.IsNullOrWhiteSpace(actor)
            ? Task.FromResult(false)
            : db.ModeratorGrants.FromSql($"SELECT * FROM ModeratorGrants WITH (HOLDLOCK) WHERE StaffId = {actor}").AnyAsync();

    public Task<bool> PermissionAsync(string admin, string target, bool grant) => Atomic(async () =>
    {
        if (string.IsNullOrWhiteSpace(admin) || string.IsNullOrWhiteSpace(target)) return false;

        string trimmedAdmin = admin.Trim();
        string trimmedTarget = target.Trim();
        if (trimmedAdmin == trimmedTarget)
        {
            Audit(trimmedAdmin, "Denied self assignment", detail: trimmedTarget);
            return false;
        }

        ModeratorGrant? existing = await db.ModeratorGrants.FindAsync(trimmedTarget);
        if (grant && existing == null)
            db.ModeratorGrants.Add(new ModeratorGrant { StaffId = trimmedTarget });
        else if (!grant && existing != null)
        {
            db.ModeratorGrants.Remove(existing);
            await db.ModerationCases.Where(x => x.ClaimedBy == trimmedTarget).ExecuteUpdateAsync(set => set
                .SetProperty(x => x.ClaimToken, (Guid?)null)
                .SetProperty(x => x.ClaimUntil, (DateTimeOffset?)null)
                .SetProperty(x => x.ClaimedBy, (string?)null));
        }

        Audit(trimmedAdmin, grant ? "Grant Moderator" : "Revoke Moderator", detail: trimmedTarget);
        return true;
    });

    public async Task<ReportSubmissionResult> SubmitReportAsync(
        Guid reporterProfileId,
        ReportSubjectKind subjectKind,
        Guid subjectId,
        ReportReason reason,
        string? detail,
        CancellationToken ct = default)
    {
        if (subjectKind is not (ReportSubjectKind.Listing or ReportSubjectKind.Profile))
            return new ReportSubmissionResult(false, "This subject cannot be reported yet.");

        if (!Enum.IsDefined(reason))
            return new ReportSubmissionResult(false, "Select a valid reason.");

        string? trimmedDetail = string.IsNullOrWhiteSpace(detail) ? null : detail.Trim();
        if (reason == ReportReason.Other && trimmedDetail == null)
            return new ReportSubmissionResult(false, "Please explain your report when selecting Other.");

        if (trimmedDetail?.Length > 1000)
            return new ReportSubmissionResult(false, "Details must be 1000 characters or fewer.");

        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                return await Atomic(async () =>
                {
                    SharingProfile? reporter = await db.Profiles.AsNoTracking()
                        .SingleOrDefaultAsync(x => x.Id == reporterProfileId, ct);
                    if (reporter == null || reporter.Suspended)
                        return new ReportSubmissionResult(false, "Your account cannot submit reports right now.", Forbidden: true);

                    Guid subjectOwnerId;
                    if (subjectKind == ReportSubjectKind.Listing)
                    {
                        Listing? listing = await db.Listings.AsNoTracking()
                            .SingleOrDefaultAsync(x => x.Id == subjectId, ct);
                        if (listing == null || listing.ModerationStatus == ListingModerationStatus.ModerationRemoved || listing.SuspensionHidden)
                            return new ReportSubmissionResult(false, "This listing is no longer available to report.");

                        subjectOwnerId = listing.OwnerId;
                    }
                    else
                    {
                        SharingProfile? targetProfile = await db.Profiles.AsNoTracking()
                            .SingleOrDefaultAsync(x => x.Id == subjectId, ct);
                        if (targetProfile == null)
                            return new ReportSubmissionResult(false, "This Member profile could not be found.");

                        subjectOwnerId = targetProfile.Id;
                    }

                    if (subjectOwnerId == reporterProfileId)
                        return new ReportSubmissionResult(false, "You cannot report your own listing or profile.", Forbidden: true);

                    ModerationCase? existing = await db.ModerationCases.SingleOrDefaultAsync(x =>
                        x.SubjectKind == subjectKind &&
                        x.SubjectId == subjectId &&
                        (x.State == ModerationCaseState.Open ||
                         x.State == ModerationCaseState.Escalated ||
                         x.State == ModerationCaseState.PendingResubmissionReview), ct);

                    if (existing == null)
                    {
                        existing = new ModerationCase
                        {
                            SubjectKind = subjectKind,
                            SubjectId = subjectId,
                            SubjectOwnerId = subjectOwnerId,
                            State = ModerationCaseState.Open,
                            Severity = ModerationSeverity.Unassigned,
                            CreatedAt = Now,
                            UpdatedAt = Now
                        };
                        db.ModerationCases.Add(existing);
                    }
                    else
                    {
                        existing.UpdatedAt = Now;
                    }

                    ModerationReport report = new()
                    {
                        CaseId = existing.Id,
                        ReporterProfileId = reporterProfileId,
                        Reason = reason,
                        Detail = trimmedDetail,
                        SubmittedAt = Now
                    };
                    db.ModerationReports.Add(report);
                    Audit(reporter.Subject, "Report submitted", existing.Id, subjectOwnerId, reason.ToString());
                    return new ReportSubmissionResult(true, CaseId: existing.Id, ReportId: report.Id);
                });
            }
            catch (DbUpdateException ex) when (attempt < 2 && ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                // Retry once another concurrent request creates the open case first.
            }
        }

        return new ReportSubmissionResult(false, "Could not submit your report right now. Please try again.");
    }
}

public sealed record ReportSubmissionResult(
    bool Accepted,
    string? Error = null,
    Guid? CaseId = null,
    Guid? ReportId = null,
    bool Forbidden = false);
