using System.Data;
using MarketConnect.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MarketConnect.Data;

public sealed partial class ModerationWorkflow(
    MarketConnectDbContext db,
    TimeProvider time,
    IOptions<ModerationOptions>? options = null)
{
    private readonly ModerationOptions _options = options?.Value ?? new ModerationOptions();

    public DateTimeOffset Now => time.GetUtcNow();

    private const string ListingUnavailable = "This listing is no longer available to report.";
    private const string ConversationUnavailable = "This conversation could not be found.";

    private DateTimeOffset RetainCaseUntil =>Now.AddYears(Math.Max(1, _options.CaseRetentionYears));

    private Task<T> AtomicAsync<T>(Func<Task<T>> work) => db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
    {
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var result = await work();
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return result;
    });

    private Task<ModerationCase?> LockCaseAsync(Guid caseId, CancellationToken ct) =>
        db.ModerationCases
            .FromSql($"SELECT * FROM ModerationCases WITH (UPDLOCK) WHERE Id = {caseId}")
            .Include(x => x.Reports)
            .SingleOrDefaultAsync(ct);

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

    private void Notify(Guid ownerId, ActivityTarget target, Guid? targetId, string summary) =>
        db.Add(new ActivityEntry
        {
            OwnerId = ownerId,
            CaseId = null,
            Target = target,
            TargetId = targetId,
            Summary = summary.Length <= 300 ? summary : summary[..300],
            At = Now,
            Seen = false
        });

    private static void ClearClaim(ModerationCase item)
    {
        item.ClaimedBy = null;
        item.ClaimToken = null;
        item.ClaimUntil = null;
    }

    private Task<Guid?> ResolveStaffMemberProfileIdAsync(string actor, string issuer, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(actor) || string.IsNullOrWhiteSpace(issuer)
            ? Task.FromResult<Guid?>(null)
            : db.Profiles.AsNoTracking()
                .Where(p => p.Issuer == issuer && p.Subject == actor)
                .Select(p => (Guid?)p.Id)
                .SingleOrDefaultAsync(ct);

    private static bool IsInvolved(ModerationCase item, Guid? staffProfileId) =>
        staffProfileId is { } pid &&
        (item.SubjectOwnerId == pid || item.Reports.Any(r => r.ReporterProfileId == pid));

    public const int ReasonMaxLength = 500;
    public const int HistoryPageSize = 50;

    private static string? ValidateReason(string? reason)
    {
        string? trimmed = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        return trimmed is { Length: <= ReasonMaxLength } ? trimmed : null;
    }

    public Task<bool> IsModeratorAsync(string actor) =>
        string.IsNullOrWhiteSpace(actor)
            ? Task.FromResult(false)
            : db.ModeratorGrants.FromSql($"SELECT * FROM ModeratorGrants WITH (HOLDLOCK) WHERE StaffId = {actor}").AnyAsync();

    public Task<bool> PermissionAsync(string admin, string target, bool grant) => AtomicAsync(async () =>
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
        else
        {
            // Already in the requested state. Record the attempt, but not as a grant or revocation.
            Audit(trimmedAdmin, grant ? "Grant Moderator unchanged" : "Revoke Moderator unchanged", detail: trimmedTarget);
            return false;
        }

        Audit(trimmedAdmin, grant ? "Grant Moderator" : "Revoke Moderator", detail: trimmedTarget);
        return true;
    });

    // A report that loses a race with a Moderator or a competing first report is retried a fixed number of times.
    private const int ReportSubmissionAttempts = 3;

    public async Task<ReportSubmissionResult> SubmitReportAsync(
        Guid reporterProfileId,
        ReportSubjectKind subjectKind,
        Guid subjectId,
        ReportReason reason,
        string? detail,
        CancellationToken ct = default)
    {
        if (RejectReportInput(subjectKind, reason, detail, out string? trimmedDetail) is { } rejected)
            return rejected;

        for (int attempt = 0; attempt < ReportSubmissionAttempts; attempt++)
        {
            try
            {
                return await AtomicAsync(() =>
                    SubmitReportOnceAsync(reporterProfileId, subjectKind, subjectId, reason, trimmedDetail, ct));
            }
            catch (DbUpdateConcurrencyException)
            {
                // A Moderator claimed, changed or closed the open case meanwhile. Retry against its current state.
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                // Another concurrent report created the open case first. Retry and attach to it.
            }
        }

        return new ReportSubmissionResult(false, "Could not submit your report right now. Please try again.");
    }

    private static ReportSubmissionResult? RejectReportInput(ReportSubjectKind subjectKind, ReportReason reason,
        string? detail, out string? trimmedDetail)
    {
        trimmedDetail = null;
        if (!Enum.IsDefined(subjectKind))
            return ReportSubmissionResult.Rejected("", "This subject cannot be reported yet.");

        if (!Enum.IsDefined(reason))
            return ReportSubmissionResult.Rejected("Reason", "Select a valid reason.");

        trimmedDetail = string.IsNullOrWhiteSpace(detail) ? null : detail.Trim();
        if (reason == ReportReason.Other && trimmedDetail == null)
            return ReportSubmissionResult.Rejected("Detail", "Please explain your report when selecting Other.");

        if (trimmedDetail?.Length > 1000)
            return ReportSubmissionResult.Rejected("Detail", "Details must be 1000 characters or fewer.");

        return null;
    }

    private async Task<ReportSubmissionResult> SubmitReportOnceAsync(Guid reporterProfileId,
        ReportSubjectKind subjectKind, Guid subjectId, ReportReason reason, string? trimmedDetail,
        CancellationToken ct)
    {
        SharingProfile? reporter = await db.Profiles.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == reporterProfileId, ct);
        if (reporter == null || reporter.Suspended)
            return new ReportSubmissionResult(false, "Your account cannot submit reports right now.", Forbidden: true);

        (Guid? reportedOwnerId, string? unavailable) =
            await ResolveReportedOwnerAsync(reporterProfileId, subjectKind, subjectId, ct);
        if (reportedOwnerId is not { } subjectOwnerId)
            return new ReportSubmissionResult(false, unavailable);

        if (subjectOwnerId == reporterProfileId)
            return new ReportSubmissionResult(false, "You cannot report your own listing or profile.", Forbidden: true);

        ModerationCase? existing = await db.ModerationCases.SingleOrDefaultAsync(x =>
            x.SubjectKind == subjectKind &&
            x.SubjectId == subjectId &&
            x.SubjectOwnerId == subjectOwnerId &&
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
        else if (existing.State == ModerationCaseState.PendingResubmissionReview)
        {
            // The listing was soft-removed and resubmitted after the visibility check above.
            // Resubmission review cannot triage reports, so don't attach one to it.
            return new ReportSubmissionResult(false, ListingUnavailable);
        }
        else
        {
            existing.UpdatedAt = Now;
            // Always send the UPDATE, even if UpdatedAt is unchanged, so the State and ClaimToken
            // concurrency check stops the report attaching to a case a Moderator just closed.
            db.Entry(existing).Property(x => x.UpdatedAt).IsModified = true;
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
    }

    // The reported Member is the listing owner, the other party to the conversation, or the profile itself.
    private async Task<(Guid? OwnerId, string? Unavailable)> ResolveReportedOwnerAsync(Guid reporterProfileId,
        ReportSubjectKind subjectKind, Guid subjectId, CancellationToken ct)
    {
        if (subjectKind == ReportSubjectKind.Listing)
        {
            Guid? listingOwnerId = await db.Listings.AsNoTracking()
                .WhereCurrent(ListingVisibility.Today(time))
                .Where(x => x.Id == subjectId)
                .Select(x => (Guid?)x.OwnerId)
                .SingleOrDefaultAsync(ct);
            return listingOwnerId == null ? (null, ListingUnavailable) : (listingOwnerId, null);
        }

        if (subjectKind == ReportSubjectKind.Conversation)
        {
            // Only a party can report a conversation. Ended exchanges can still be reported.
            var parties = await db.Exchanges.AsNoTracking()
                .Where(x => x.Id == subjectId && (x.SeekerId == reporterProfileId || x.SharerId == reporterProfileId))
                .Select(x => new { x.SeekerId, x.SharerId })
                .SingleOrDefaultAsync(ct);
            if (parties == null)
                return (null, ConversationUnavailable);

            return (parties.SeekerId == reporterProfileId ? parties.SharerId : parties.SeekerId, null);
        }

        SharingProfile? targetProfile = await db.Profiles.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == subjectId, ct);
        return targetProfile == null ? (null, "This Member profile could not be found.") : (targetProfile.Id, null);
    }

    public Task<List<ModerationQueueItem>?> GetQueueAsync(string actor, string issuer, CancellationToken ct = default) =>
        AtomicAsync<List<ModerationQueueItem>?>(async () =>
        {
            if (!await IsModeratorAsync(actor))
            {
                Audit(actor, "Denied queue");
                return null;
            }

            Guid? staffProfileId = await ResolveStaffMemberProfileIdAsync(actor, issuer, ct);
            List<ModerationCase> openCases = await db.ModerationCases.AsNoTracking()
                .Include(x => x.Reports)
                .Where(x => (x.State == ModerationCaseState.Open || x.State == ModerationCaseState.PendingResubmissionReview) &&
                            (staffProfileId == null ||
                             (x.SubjectOwnerId != staffProfileId.Value &&
                              !x.Reports.Any(r => r.ReporterProfileId == staffProfileId.Value))))
                .OrderBy(x =>
                    x.Severity == ModerationSeverity.Critical ? 0 :
                    x.Severity == ModerationSeverity.High ? 1 :
                    x.Severity == ModerationSeverity.Medium ? 2 :
                    x.Severity == ModerationSeverity.Unassigned ? 3 : 4)
                .ThenBy(x => x.CreatedAt)
                .ThenBy(x => x.Id)
                .ToListAsync(ct);

            if (openCases.Count == 0) return [];

            return await BuildQueueItemsAsync(openCases, ct);
        });

    public async Task<ModerationCaseDetail?> ClaimCaseAsync(string actor, string issuer, Guid caseId, CancellationToken ct = default)
    {
        try
        {
            return await AtomicAsync<ModerationCaseDetail?>(async () =>
            {
                if (!await IsModeratorAsync(actor))
                {
                    Audit(actor, "Denied Claim", caseId);
                    return null;
                }

                ModerationCase? item = await LockCaseAsync(caseId, ct);
                if (item == null)
                {
                    Audit(actor, "Unknown case", caseId);
                    return null;
                }

                Guid? staffProfileId = await ResolveStaffMemberProfileIdAsync(actor, issuer, ct);
                bool activeOtherClaim = item.ClaimUntil > Now && item.ClaimedBy != actor;
                if (IsInvolved(item, staffProfileId) ||
                    item.State is not (ModerationCaseState.Open or ModerationCaseState.PendingResubmissionReview) ||
                    activeOtherClaim)
                {
                    Audit(actor, "Denied Claim", item.Id, item.SubjectOwnerId);
                    return null;
                }

                item.ClaimedBy = actor;
                item.ClaimToken = Guid.NewGuid();
                item.ClaimUntil = Now.AddMinutes(15);
                item.UpdatedAt = Now;
                Audit(actor, "Claim", item.Id, item.SubjectOwnerId);

                return await BuildCaseDetailAsync(item, viewer: null, ct);
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }
    }

    // Renders the case for its claimant. For a conversation case this is also the gate on private content: the
    // messages and terms are included only after this Moderator opened them for this case, and each render is audited.
    public Task<ModerationCaseDetail?> GetCaseDetailAsync(string actor, string issuer, Guid caseId, Guid claimToken, CancellationToken ct = default) =>
        AtomicAsync<ModerationCaseDetail?>(async () =>
        {
            if (!await IsModeratorAsync(actor))
            {
                Audit(actor, "Denied View", caseId);
                return null;
            }

            ModerationCase? item = await db.ModerationCases.AsNoTracking()
                .Include(x => x.Reports)
                .SingleOrDefaultAsync(x => x.Id == caseId, ct);
            if (item == null) return null;

            Guid? staffProfileId = await ResolveStaffMemberProfileIdAsync(actor, issuer, ct);
            if (IsInvolved(item, staffProfileId) ||
                item.State is not (ModerationCaseState.Open or ModerationCaseState.PendingResubmissionReview) ||
                item.ClaimUntil <= Now ||
                item.ClaimedBy != actor ||
                item.ClaimToken != claimToken)
            {
                Audit(actor, "Denied View", item.Id, item.SubjectOwnerId);
                return null;
            }

            return await BuildCaseDetailAsync(item, viewer: actor, ct);
        });

    public async Task<bool> RenewClaimAsync(string actor, string issuer, Guid caseId, Guid claimToken, CancellationToken ct = default)
    {
        try
        {
            return await AtomicAsync(async () =>
            {
                ModerationCase? item = await ValidateClaimedOpenCaseAsync(actor, issuer, caseId, claimToken, "Renew", allowResubmission: true, ct);
                if (item == null) return false;
                item.ClaimUntil = Now.AddMinutes(15);
                item.UpdatedAt = Now;
                Audit(actor, "Renew", item.Id, item.SubjectOwnerId);
                return true;
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    public async Task<bool> ReleaseClaimAsync(string actor, string issuer, Guid caseId, Guid claimToken, CancellationToken ct = default)
    {
        try
        {
            return await AtomicAsync(async () =>
            {
                ModerationCase? item = await ValidateClaimedOpenCaseAsync(actor, issuer, caseId, claimToken, "Release", allowResubmission: true, ct);
                if (item == null) return false;
                ClearClaim(item);
                item.UpdatedAt = Now;
                Audit(actor, "Release", item.Id, item.SubjectOwnerId);
                return true;
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    public async Task<bool> AssignSeverityAsync(
        string actor,
        string issuer,
        Guid caseId,
        Guid claimToken,
        ModerationSeverity severity,
        CancellationToken ct = default)
    {
        if (!Enum.IsDefined(severity)) return false;

        try
        {
            return await AtomicAsync(async () =>
            {
                ModerationCase? item = await ValidateClaimedOpenCaseAsync(actor, issuer, caseId, claimToken, "AssignSeverity", allowResubmission: true, ct);
                if (item == null) return false;

                item.Severity = severity;
                item.ClaimUntil = Now.AddMinutes(15);
                item.UpdatedAt = Now;
                Audit(actor, $"Severity {severity}", item.Id, item.SubjectOwnerId);
                return true;
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    public async Task<bool> DismissCaseAsync(
        string actor,
        string issuer,
        Guid caseId,
        Guid claimToken,
        string? reason,
        CancellationToken ct = default)
    {
        string? trimmedReason = ValidateReason(reason);
        if (trimmedReason == null) return false;

        try
        {
            return await AtomicAsync(async () =>
            {
                ModerationCase? item = await ValidateClaimedOpenCaseAsync(actor, issuer, caseId, claimToken, "Dismiss", allowResubmission: false, ct);
                if (item == null) return false;

                item.State = ModerationCaseState.Dismissed;
                item.ResolvedAt = Now;
                item.ResolvedBy = actor;
                item.ResolutionReason = trimmedReason;
                item.RetainUntilUtc = RetainCaseUntil;
                item.UpdatedAt = Now;
                ClearClaim(item);

                foreach (Guid reporterId in item.Reports.Select(r => r.ReporterProfileId).Distinct())
                    Notify(reporterId, ActivityTarget.ReportOutcome, item.Id, "Your report was reviewed and dismissed.");

                Audit(actor, "Dismissed", item.Id, item.SubjectOwnerId, trimmedReason);
                return true;
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    public async Task<bool> UpholdListingAsync(
        string actor,
        string issuer,
        Guid caseId,
        Guid claimToken,
        bool permanent,
        string? reason,
        CancellationToken ct = default)
    {
        string? trimmedReason = ValidateReason(reason);
        if (trimmedReason == null) return false;

        try
        {
            return await AtomicAsync(async () =>
            {
                ModerationCase? item = await ValidateClaimedOpenCaseAsync(actor, issuer, caseId, claimToken, "UpholdListing", allowResubmission: false, ct);
                if (item == null || item.SubjectKind != ReportSubjectKind.Listing) return false;

                Listing? listing = await db.Listings.SingleOrDefaultAsync(x => x.Id == item.SubjectId, ct);
                if (listing == null) return false;

                listing.ModerationStatus = permanent
                    ? ListingModerationStatus.ModerationRemoved
                    : ListingModerationStatus.SoftRemoved;
                listing.ModerationReason = trimmedReason;
                listing.Version = Guid.NewGuid();

                item.State = permanent ? ModerationCaseState.UpheldRemoved : ModerationCaseState.UpheldSoftRemoved;
                item.ResolvedAt = Now;
                item.ResolvedBy = actor;
                item.ResolutionReason = trimmedReason;
                item.RetainUntilUtc = RetainCaseUntil;
                item.UpdatedAt = Now;
                ClearClaim(item);

                Notify(
                    listing.OwnerId,
                    permanent ? ActivityTarget.ListingRemoval : ActivityTarget.ListingResubmit,
                    listing.Id,
                    permanent ? $"Listing removed: {trimmedReason}" : $"Listing hidden pending revision: {trimmedReason}");

                string reporterOutcome = permanent
                    ? "Your report was upheld and the listing was removed."
                    : "Your report was upheld and the listing was hidden until the Sharer revises it.";
                foreach (Guid reporterId in item.Reports.Select(r => r.ReporterProfileId).Distinct())
                    Notify(reporterId, ActivityTarget.ReportOutcome, item.Id, reporterOutcome);

                Audit(actor, permanent ? "Upheld permanent listing removal" : "Upheld soft listing removal", item.Id, listing.OwnerId, trimmedReason);
                return true;
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    private Task<bool> HasActiveListingCaseAsync(Guid listingId, CancellationToken ct)
    {
        return db.ModerationCases.AnyAsync(x =>
            x.SubjectKind == ReportSubjectKind.Listing &&
            x.SubjectId == listingId &&
            (x.State == ModerationCaseState.Open ||
             x.State == ModerationCaseState.Escalated ||
             x.State == ModerationCaseState.PendingResubmissionReview), ct);
    }

    public Task<bool> ResubmitSoftRemovedListingAsync(
        Guid ownerProfileId,
        Guid listingId,
        DateOnly today,
        Action<Listing, List<ListingPhoto>> applyEdits,
        IReadOnlyList<Guid> keepPhotoIds,
        CancellationToken ct = default) =>
        AtomicAsync(async () =>
        {
            SharingProfile? owner = await db.Profiles.SingleOrDefaultAsync(x => x.Id == ownerProfileId, ct);
            if (owner == null || owner.Suspended) return false;

            Listing? listing = await db.Listings
                .SingleOrDefaultAsync(x => x.Id == listingId && x.OwnerId == ownerProfileId, ct);
            if (listing == null || listing.ModerationStatus != ListingModerationStatus.SoftRemoved || listing.Expired(today))
                return false;

            if (await HasActiveListingCaseAsync(listingId, ct)) return false;

            var candidates = await db.ListingPhotos.AsNoTracking()
                .Where(p => p.OwnerId == ownerProfileId &&
                            (p.ListingId == listingId ||
                             (keepPhotoIds.Contains(p.Id) && p.ListingId == null && p.Expires > Now)))
                .Select(p => new PhotoMetadata(p.Id, p.ListingId, p.Position, p.Expires))
                .ToListAsync(ct);

            HashSet<Guid> keepSet = keepPhotoIds.ToHashSet();
            var existingPhotos = candidates.Where(p => p.ListingId == listingId).ToList();
            var keptCandidates = candidates.Where(p => keepSet.Contains(p.Id)).ToList();
            if (keptCandidates.Count != keepPhotoIds.Count) return false;
            List<Guid> order = keepPhotoIds.ToList();
            keptCandidates = keptCandidates.OrderBy(p => order.IndexOf(p.Id)).ToList();
            List<ListingPhoto> photos = keptCandidates
                .Select(p => new ListingPhoto
                {
                    Id = p.Id,
                    ListingId = p.ListingId,
                    Position = p.Position,
                    Expires = p.Expires,
                    Jpeg = Array.Empty<byte>()
                })
                .ToList();

            applyEdits(listing, photos);
            if (listing.Expired(today))
            {
                // Atomic saves whatever is tracked, so drop the rejected edits before returning.
                db.ChangeTracker.Clear();
                return false;
            }

            listing.ModerationStatus = ListingModerationStatus.SoftRemoved;
            listing.Version = Guid.NewGuid();
            foreach (var removed in existingPhotos.Where(p => !keepSet.Contains(p.Id)))
            {
                ListingPhoto? tracked = db.ListingPhotos.Local.FirstOrDefault(p => p.Id == removed.Id);
                if (tracked != null)
                {
                    db.ListingPhotos.Remove(tracked);
                }
                else
                {
                    ListingPhoto stub = new()
                    {
                        Id = removed.Id,
                        ListingId = removed.ListingId,
                        Position = removed.Position,
                        Expires = removed.Expires,
                        Jpeg = Array.Empty<byte>()
                    };
                    db.ListingPhotos.Attach(stub);
                    db.ListingPhotos.Remove(stub);
                }
            }

            for (int i = 0; i < keptCandidates.Count; i++)
            {
                var kept = keptCandidates[i];
                ListingPhoto? tracked = db.ListingPhotos.Local.FirstOrDefault(p => p.Id == kept.Id);
                if (tracked != null)
                {
                    tracked.ListingId = listing.Id;
                    tracked.Position = i;
                    tracked.Expires = null;
                }
                else
                {
                    ListingPhoto stub = new()
                    {
                        Id = kept.Id,
                        ListingId = kept.ListingId,
                        Position = kept.Position,
                        Expires = kept.Expires,
                        Jpeg = Array.Empty<byte>()
                    };
                    var entry = db.ListingPhotos.Attach(stub);
                    stub.ListingId = listing.Id;
                    stub.Position = i;
                    stub.Expires = null;
                    entry.Property(x => x.ListingId).IsModified = true;
                    entry.Property(x => x.Position).IsModified = true;
                    entry.Property(x => x.Expires).IsModified = true;
                }
            }

            ModerationCase resubmissionCase = new()
            {
                SubjectKind = ReportSubjectKind.Listing,
                SubjectId = listing.Id,
                SubjectOwnerId = ownerProfileId,
                State = ModerationCaseState.PendingResubmissionReview,
                Severity = ModerationSeverity.Unassigned,
                CreatedAt = Now,
                UpdatedAt = Now
            };
            db.ModerationCases.Add(resubmissionCase);
            Audit(owner.Subject, "Resubmitted soft-removed listing", resubmissionCase.Id, ownerProfileId);
            return true;
        });

    public async Task<bool> ReviewResubmissionAsync(
        string actor,
        string issuer,
        Guid caseId,
        Guid claimToken,
        bool approve,
        string? reason,
        CancellationToken ct = default)
    {
        string? trimmedReason = approve ? "Resubmission approved" : ValidateReason(reason);
        if (trimmedReason == null) return false;

        try
        {
            return await AtomicAsync(async () =>
            {
                ModerationCase? item = await ValidateClaimedOpenCaseAsync(actor, issuer, caseId, claimToken, "ReviewResubmission", allowResubmission: true, ct);
                if (item == null || item.State != ModerationCaseState.PendingResubmissionReview || item.SubjectKind != ReportSubjectKind.Listing)
                    return false;

                Listing? listing = await db.Listings.SingleOrDefaultAsync(x => x.Id == item.SubjectId, ct);
                if (listing == null) return false;

                if (approve)
                {
                    listing.ModerationStatus = ListingModerationStatus.None;
                    listing.ModerationReason = null;
                    listing.Version = Guid.NewGuid();
                    item.State = ModerationCaseState.ResubmissionApproved;
                    Notify(listing.OwnerId, ActivityTarget.Listing, listing.Id, "Your revised listing was approved and restored.");
                    Audit(actor, "Approved listing resubmission", item.Id, listing.OwnerId);
                }
                else
                {
                    listing.ModerationStatus = ListingModerationStatus.ModerationRemoved;
                    listing.ModerationReason = trimmedReason;
                    listing.Version = Guid.NewGuid();
                    item.State = ModerationCaseState.UpheldRemoved;
                    Notify(listing.OwnerId, ActivityTarget.ListingRemoval, listing.Id, $"Listing permanently removed: {trimmedReason}");
                    Audit(actor, "Rejected listing resubmission", item.Id, listing.OwnerId, trimmedReason);
                }

                item.ResolvedAt = Now;
                item.ResolvedBy = actor;
                item.ResolutionReason = trimmedReason;
                item.RetainUntilUtc = RetainCaseUntil;
                item.UpdatedAt = Now;
                ClearClaim(item);
                return true;
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    public async Task<bool> IssueWarningAsync(
        string actor,
        string issuer,
        Guid caseId,
        Guid claimToken,
        string? reason,
        CancellationToken ct = default)
    {
        string? trimmedReason = ValidateReason(reason);
        if (trimmedReason == null) return false;

        try
        {
            return await AtomicAsync(async () =>
            {
                ModerationCase? item = await ValidateClaimedOpenCaseAsync(actor, issuer, caseId, claimToken, "IssueWarning", allowResubmission: false, ct);
                if (item == null || item.SubjectKind is not (ReportSubjectKind.Profile or ReportSubjectKind.Conversation)) return false;

                FinaliseMemberCase(item, actor, trimmedReason, ModerationCaseState.UpheldWarned);
                Audit(actor, "Issued formal warning", item.Id, item.SubjectOwnerId, trimmedReason);
                return true;
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    public async Task<bool> EscalateCaseAsync(
        string actor,
        string issuer,
        Guid caseId,
        Guid claimToken,
        string? escalationNote,
        CancellationToken ct = default)
    {
        string? trimmedNote = ValidateReason(escalationNote);
        if (trimmedNote == null) return false;

        try
        {
            return await AtomicAsync(async () =>
            {
                ModerationCase? item = await ValidateClaimedOpenCaseAsync(actor, issuer, caseId, claimToken, "Escalate", allowResubmission: false, ct);
                if (item == null || item.SubjectKind is not (ReportSubjectKind.Profile or ReportSubjectKind.Conversation)) return false;

                item.State = ModerationCaseState.Escalated;
                item.EscalationNote = trimmedNote;
                item.UpdatedAt = Now;
                ClearClaim(item);

                Audit(actor, "Escalated to Administrator", item.Id, item.SubjectOwnerId, trimmedNote);
                return true;
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    public async Task<ModerationHistoryPage?> GetCaseHistoryAsync(
        string actor,
        bool allowSysAdmin = false,
        int page = 1,
        CancellationToken ct = default)
    {
        if (!allowSysAdmin && !await IsModeratorAsync(actor)) return null;

        int safePage = Math.Clamp(page, 1, int.MaxValue / HistoryPageSize);
        // Fetch one extra row to learn whether a next page exists without a separate COUNT.
        var rows = await db.ModerationCases.AsNoTracking()
            .Where(x => x.State != ModerationCaseState.Open && x.State != ModerationCaseState.PendingResubmissionReview)
            .OrderByDescending(x => x.ResolvedAt ?? x.UpdatedAt)
            .ThenByDescending(x => x.CreatedAt)
            .ThenBy(x => x.Id)
            .Skip((safePage - 1) * HistoryPageSize)
            .Take(HistoryPageSize + 1)
            .Select(x => new { Case = x, ReportCount = x.Reports.Count })
            .ToListAsync(ct);

        bool hasMore = rows.Count > HistoryPageSize;
        if (hasMore) rows.RemoveAt(HistoryPageSize);
        if (rows.Count == 0) return new ModerationHistoryPage([], safePage, HasMore: false);

        List<ModerationCase> cases = rows.Select(x => x.Case).ToList();
        Dictionary<Guid, string> listingTitles = await LoadListingTitlesAsync(cases, ct);
        Dictionary<Guid, string> profileNames = await LoadProfileNamesAsync(cases, ct);

        List<ModerationHistoryItem> items = rows.Select(row => new ModerationHistoryItem(
            row.Case.Id,
            row.Case.SubjectKind,
            row.Case.SubjectId,
            ResolveSubjectTitle(row.Case, listingTitles, profileNames),
            profileNames.GetValueOrDefault(row.Case.SubjectOwnerId, "Unknown Member"),
            row.Case.State,
            row.Case.Severity,
            row.ReportCount,
            row.Case.CreatedAt,
            row.Case.ResolvedAt,
            row.Case.ResolvedBy,
            row.Case.ResolutionReason,
            row.Case.EscalationNote,
            row.Case.RetainUntilUtc)).ToList();

        return new ModerationHistoryPage(items, safePage, hasMore);
    }

    private async Task<ModerationCase?> ValidateClaimedOpenCaseAsync(
        string actor,
        string issuer,
        Guid caseId,
        Guid claimToken,
        string actionName,
        bool allowResubmission,
        CancellationToken ct)
    {
        if (!await IsModeratorAsync(actor))
        {
            Audit(actor, $"Denied {actionName}", caseId);
            return null;
        }

        ModerationCase? item = await LockCaseAsync(caseId, ct);
        if (item == null)
        {
            Audit(actor, "Unknown case", caseId);
            return null;
        }

        Guid? staffProfileId = await ResolveStaffMemberProfileIdAsync(actor, issuer, ct);
        bool validState = item.State == ModerationCaseState.Open ||
                          (allowResubmission && item.State == ModerationCaseState.PendingResubmissionReview);

        if (IsInvolved(item, staffProfileId) ||
            !validState ||
            item.ClaimUntil <= Now ||
            item.ClaimedBy != actor ||
            item.ClaimToken != claimToken)
        {
            Audit(actor, $"Denied {actionName}", item.Id, item.SubjectOwnerId);
            return null;
        }

        return item;
    }

    private async Task<List<ModerationQueueItem>> BuildQueueItemsAsync(List<ModerationCase> cases, CancellationToken ct)
    {
        Dictionary<Guid, string> listingTitles = await LoadListingTitlesAsync(cases, ct);
        Dictionary<Guid, string> profileNames = await LoadProfileNamesAsync(cases, ct);

        return cases.Select(x => new ModerationQueueItem(
            x.Id,
            x.SubjectKind,
            x.SubjectId,
            ResolveSubjectTitle(x, listingTitles, profileNames),
            profileNames.GetValueOrDefault(x.SubjectOwnerId, "Unknown Member"),
            x.State,
            x.Severity,
            x.CreatedAt,
            x.Reports.Count,
            x.Reports.Select(r => r.Reason).Distinct().ToArray(),
            x.Reports.Select(r => profileNames.GetValueOrDefault(r.ReporterProfileId, "Member")).Distinct().ToArray(),
            x.ClaimedBy,
            x.ClaimUntil)).ToList();
    }

    private async Task<ModerationCaseDetail> BuildCaseDetailAsync(ModerationCase item, string? viewer, CancellationToken ct)
    {
        Dictionary<Guid, string> listingTitles = await LoadListingTitlesAsync([item], ct);
        Dictionary<Guid, string> profileNames = await LoadProfileNamesAsync([item], ct);

        string? subjectDescription = item.EscalationNote;
        if (item.SubjectKind == ReportSubjectKind.Listing)
        {
            subjectDescription = await db.Listings.AsNoTracking()
                .Where(x => x.Id == item.SubjectId)
                .Select(x => x.Description)
                .SingleOrDefaultAsync(ct);
        }

        List<ModerationReportDetail> reports = item.Reports
            .OrderBy(r => r.SubmittedAt)
            .Select(r => new ModerationReportDetail(
                r.Id,
                profileNames.GetValueOrDefault(r.ReporterProfileId, "Member"),
                r.Reason,
                r.Detail,
                r.SubmittedAt))
            .ToList();

        return new ModerationCaseDetail(
            item.Id,
            item.SubjectKind,
            item.SubjectId,
            ResolveSubjectTitle(item, listingTitles, profileNames),
            subjectDescription,
            item.SubjectOwnerId,
            profileNames.GetValueOrDefault(item.SubjectOwnerId, "Unknown Member"),
            item.State,
            item.Severity,
            item.CreatedAt,
            item.ClaimToken!.Value,
            item.ClaimUntil!.Value,
            reports)
        {
            ConversationAccess = item.SubjectKind == ReportSubjectKind.Conversation ? await ConversationAccessAsync(item.Id, ct) : [],
            Conversation = item.SubjectKind == ReportSubjectKind.Conversation && viewer != null
                ? await ViewConversationAsync(item, viewer, ct)
                : null
        };
    }

    // Keyed by subject: a listing's own title, or for a conversation the title of the exchange's listing.
    private async Task<Dictionary<Guid, string>> LoadListingTitlesAsync(IReadOnlyCollection<ModerationCase> cases, CancellationToken ct)
    {
        Guid[] listingIds = cases.Where(x => x.SubjectKind == ReportSubjectKind.Listing).Select(x => x.SubjectId).Distinct().ToArray();
        Guid[] exchangeIds = cases.Where(x => x.SubjectKind == ReportSubjectKind.Conversation).Select(x => x.SubjectId).Distinct().ToArray();
        Dictionary<Guid, string> titles = listingIds.Length == 0
            ? []
            : await db.Listings.AsNoTracking()
                .Where(x => listingIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.Title, ct);
        if (exchangeIds.Length > 0)
        {
            var conversations = await (from e in db.Exchanges.AsNoTracking()
                                       join l in db.Listings on e.ListingId equals l.Id
                                       where exchangeIds.Contains(e.Id)
                                       select new { e.Id, l.Title }).ToListAsync(ct);
            foreach (var conversation in conversations) titles[conversation.Id] = conversation.Title;
        }
        return titles;
    }

    private async Task<Dictionary<Guid, string>> LoadProfileNamesAsync(IReadOnlyCollection<ModerationCase> cases, CancellationToken ct)
    {
        Guid[] profileIds = cases.Select(x => x.SubjectOwnerId)
            .Concat(cases.Where(x => x.SubjectKind == ReportSubjectKind.Profile).Select(x => x.SubjectId))
            .Concat(cases.SelectMany(x => x.Reports.Select(r => r.ReporterProfileId)))
            .Distinct()
            .ToArray();

        return profileIds.Length == 0
            ? []
            : await db.Profiles.AsNoTracking()
                .Where(x => profileIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.ProfileName, ct);
    }

    private sealed record PhotoMetadata(Guid Id, Guid? ListingId, int Position, DateTimeOffset? Expires);

    private static string ResolveSubjectTitle(
        ModerationCase item,
        IReadOnlyDictionary<Guid, string> listingTitles,
        IReadOnlyDictionary<Guid, string> profileNames) =>
        item.SubjectKind switch
        {
            ReportSubjectKind.Listing => listingTitles.GetValueOrDefault(item.SubjectId, "Listing"),
            ReportSubjectKind.Conversation => listingTitles.TryGetValue(item.SubjectId, out var title)
                ? $"Conversation about “{title}”"
                : "Conversation",
            _ => profileNames.GetValueOrDefault(item.SubjectId, "Member profile")
        };
}

public sealed record ReportSubmissionResult(
    bool Accepted,
    string? Error = null,
    Guid? CaseId = null,
    Guid? ReportId = null,
    bool Forbidden = false)
{
    public IReadOnlyList<FieldError> FieldErrors { get; init; } = [];

    public static ReportSubmissionResult Rejected(string field, string message) =>
        new(false, message) { FieldErrors = [new FieldError(field, message)] };

    public bool Equals(ReportSubmissionResult? other) =>
        other is not null &&
        Accepted == other.Accepted &&
        string.Equals(Error, other.Error, StringComparison.Ordinal) &&
        CaseId == other.CaseId &&
        ReportId == other.ReportId &&
        Forbidden == other.Forbidden;

    public override int GetHashCode() => HashCode.Combine(Accepted, Error, CaseId, ReportId, Forbidden);
}

public sealed record ModerationQueueItem(
    Guid CaseId,
    ReportSubjectKind SubjectKind,
    Guid SubjectId,
    string SubjectTitle,
    string SubjectOwnerName,
    ModerationCaseState State,
    ModerationSeverity Severity,
    DateTimeOffset CreatedAt,
    int ReportCount,
    IReadOnlyList<ReportReason> Reasons,
    IReadOnlyList<string> Reporters,
    string? ClaimedBy,
    DateTimeOffset? ClaimUntil);

public sealed record ModerationReportDetail(
    Guid ReportId,
    string ReporterName,
    ReportReason Reason,
    string? Detail,
    DateTimeOffset SubmittedAt);

public sealed record ModerationCaseDetail(
    Guid CaseId,
    ReportSubjectKind SubjectKind,
    Guid SubjectId,
    string SubjectTitle,
    string? SubjectDescription,
    Guid SubjectOwnerId,
    string SubjectOwnerName,
    ModerationCaseState State,
    ModerationSeverity Severity,
    DateTimeOffset CreatedAt,
    Guid ClaimToken,
    DateTimeOffset ClaimUntil,
    IReadOnlyList<ModerationReportDetail> Reports)
{
    // Who opened or viewed a reported conversation, oldest first. Empty for other kinds of case.
    public IReadOnlyList<ConversationAccessEntry> ConversationAccess { get; init; } = [];

    // The messages and terms, present only once the viewing Moderator has opened the conversation for this case.
    public ConversationTranscript? Conversation { get; init; }
}

public sealed record ModerationHistoryItem(
    Guid CaseId,
    ReportSubjectKind SubjectKind,
    Guid SubjectId,
    string SubjectTitle,
    string SubjectOwnerName,
    ModerationCaseState State,
    ModerationSeverity Severity,
    int ReportCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt,
    string? ResolvedBy,
    string? ResolutionReason,
    string? EscalationNote,
    DateTimeOffset? RetainUntilUtc);

public sealed record ModerationHistoryPage(
    IReadOnlyList<ModerationHistoryItem> Items,
    int Page,
    bool HasMore);
