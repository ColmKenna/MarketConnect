using System.Data;
using MarketConnect.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MarketConnect.Data;

public sealed class ModerationWorkflow(
    MarketConnectDbContext db,
    TimeProvider time,
    IOptions<ModerationOptions>? options = null)
{
    private readonly ModerationOptions _options = options?.Value ?? new ModerationOptions();

    public DateTimeOffset Now => time.GetUtcNow();

    private DateTimeOffset RetainCaseUntil => Now.AddYears(Math.Max(1, _options.CaseRetentionYears));

    private Task<T> Atomic<T>(Func<Task<T>> work) => db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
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

    private static string? ValidateReason(string? reason)
    {
        string? trimmed = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        return trimmed is { Length: <= 500 } ? trimmed : null;
    }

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

    public Task<List<ModerationQueueItem>?> GetQueueAsync(string actor, string issuer, CancellationToken ct = default) =>
        Atomic<List<ModerationQueueItem>?>(async () =>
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
            return await Atomic<ModerationCaseDetail?>(async () =>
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

                return await BuildCaseDetailAsync(item, ct);
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }
    }

    public Task<ModerationCaseDetail?> GetCaseDetailAsync(string actor, string issuer, Guid caseId, Guid claimToken, CancellationToken ct = default) =>
        Atomic<ModerationCaseDetail?>(async () =>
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

            return await BuildCaseDetailAsync(item, ct);
        });

    public async Task<bool> RenewClaimAsync(string actor, string issuer, Guid caseId, Guid claimToken, CancellationToken ct = default)
    {
        try
        {
            return await Atomic(async () =>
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
            return await Atomic(async () =>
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
            return await Atomic(async () =>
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
            return await Atomic(async () =>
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
            return await Atomic(async () =>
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

                foreach (Guid reporterId in item.Reports.Select(r => r.ReporterProfileId).Distinct())
                    Notify(reporterId, ActivityTarget.ReportOutcome, item.Id, "Your report was upheld and the listing was removed.");

                Audit(actor, permanent ? "Upheld permanent listing removal" : "Upheld soft listing removal", item.Id, listing.OwnerId, trimmedReason);
                return true;
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    public Task<bool> ResubmitSoftRemovedListingAsync(
        Guid ownerProfileId,
        Guid listingId,
        DateOnly today,
        Action<Listing, List<ListingPhoto>> applyEdits,
        IReadOnlyList<Guid> keepPhotoIds,
        CancellationToken ct = default) =>
        Atomic(async () =>
        {
            SharingProfile? owner = await db.Profiles.SingleOrDefaultAsync(x => x.Id == ownerProfileId, ct);
            if (owner == null || owner.Suspended) return false;

            Listing? listing = await db.Listings.Include(x => x.Photos)
                .SingleOrDefaultAsync(x => x.Id == listingId && x.OwnerId == ownerProfileId, ct);
            if (listing == null || listing.ModerationStatus != ListingModerationStatus.SoftRemoved || listing.Expired(today))
                return false;

            bool activeCaseExists = await db.ModerationCases.AnyAsync(x =>
                x.SubjectKind == ReportSubjectKind.Listing &&
                x.SubjectId == listingId &&
                (x.State == ModerationCaseState.Open ||
                 x.State == ModerationCaseState.Escalated ||
                 x.State == ModerationCaseState.PendingResubmissionReview), ct);
            if (activeCaseExists) return false;

            List<ListingPhoto> photos = await db.ListingPhotos
                .Where(p => keepPhotoIds.Contains(p.Id) && p.OwnerId == ownerProfileId &&
                            ((p.ListingId == null && p.Expires > Now) || p.ListingId == listingId))
                .ToListAsync(ct);
            if (photos.Count != keepPhotoIds.Count) return false;
            photos = photos.OrderBy(p => keepPhotoIds.ToList().IndexOf(p.Id)).ToList();

            applyEdits(listing, photos);
            if (listing.Expired(today)) return false;

            listing.ModerationStatus = ListingModerationStatus.SoftRemoved;
            listing.Version = Guid.NewGuid();
            db.ListingPhotos.RemoveRange(listing.Photos.Except(photos).ToList());
            for (int i = 0; i < photos.Count; i++)
            {
                photos[i].ListingId = listing.Id;
                photos[i].Position = i;
                photos[i].Expires = null;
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
            return await Atomic(async () =>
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
            return await Atomic(async () =>
            {
                ModerationCase? item = await ValidateClaimedOpenCaseAsync(actor, issuer, caseId, claimToken, "IssueWarning", allowResubmission: false, ct);
                if (item == null || item.SubjectKind != ReportSubjectKind.Profile) return false;

                ModerationWarning warning = new()
                {
                    CaseId = item.Id,
                    MemberProfileId = item.SubjectOwnerId,
                    IssuedBy = actor,
                    Reason = trimmedReason,
                    IssuedAt = Now,
                    RetainUntilUtc = RetainCaseUntil
                };
                db.ModerationWarnings.Add(warning);

                item.State = ModerationCaseState.UpheldWarned;
                item.ResolvedAt = Now;
                item.ResolvedBy = actor;
                item.ResolutionReason = trimmedReason;
                item.RetainUntilUtc = RetainCaseUntil;
                item.UpdatedAt = Now;
                ClearClaim(item);

                Notify(item.SubjectOwnerId, ActivityTarget.Warning, warning.Id, $"Formal warning: {trimmedReason}");
                foreach (Guid reporterId in item.Reports.Select(r => r.ReporterProfileId).Distinct())
                    Notify(reporterId, ActivityTarget.ReportOutcome, item.Id, "Your report was upheld and action was taken.");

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
            return await Atomic(async () =>
            {
                ModerationCase? item = await ValidateClaimedOpenCaseAsync(actor, issuer, caseId, claimToken, "Escalate", allowResubmission: false, ct);
                if (item == null || item.SubjectKind != ReportSubjectKind.Profile) return false;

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

    public async Task<List<ModerationHistoryItem>?> GetCaseHistoryAsync(
        string actor,
        bool allowSysAdmin = false,
        CancellationToken ct = default)
    {
        if (!allowSysAdmin && !await IsModeratorAsync(actor)) return null;

        List<ModerationCase> closedOrEscalated = await db.ModerationCases.AsNoTracking()
            .Include(x => x.Reports)
            .Where(x => x.State != ModerationCaseState.Open && x.State != ModerationCaseState.PendingResubmissionReview)
            .OrderByDescending(x => x.ResolvedAt ?? x.UpdatedAt)
            .ThenByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

        if (closedOrEscalated.Count == 0) return [];

        Dictionary<Guid, string> listingTitles = await LoadListingTitlesAsync(closedOrEscalated, ct);
        Dictionary<Guid, string> profileNames = await LoadProfileNamesAsync(closedOrEscalated, ct);

        return closedOrEscalated.Select(x => new ModerationHistoryItem(
            x.Id,
            x.SubjectKind,
            x.SubjectId,
            ResolveSubjectTitle(x, listingTitles, profileNames),
            profileNames.GetValueOrDefault(x.SubjectOwnerId, "Unknown Member"),
            x.State,
            x.Severity,
            x.Reports.Count,
            x.CreatedAt,
            x.ResolvedAt,
            x.ResolvedBy,
            x.ResolutionReason,
            x.EscalationNote,
            x.RetainUntilUtc)).ToList();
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

    private async Task<ModerationCaseDetail> BuildCaseDetailAsync(ModerationCase item, CancellationToken ct)
    {
        Dictionary<Guid, string> listingTitles = await LoadListingTitlesAsync([item], ct);
        Dictionary<Guid, string> profileNames = await LoadProfileNamesAsync([item], ct);

        string? subjectDescription = null;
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
            reports);
    }

    private async Task<Dictionary<Guid, string>> LoadListingTitlesAsync(IReadOnlyCollection<ModerationCase> cases, CancellationToken ct)
    {
        Guid[] listingIds = cases.Where(x => x.SubjectKind == ReportSubjectKind.Listing).Select(x => x.SubjectId).Distinct().ToArray();
        return listingIds.Length == 0
            ? []
            : await db.Listings.AsNoTracking()
                .Where(x => listingIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.Title, ct);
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

    private static string ResolveSubjectTitle(
        ModerationCase item,
        IReadOnlyDictionary<Guid, string> listingTitles,
        IReadOnlyDictionary<Guid, string> profileNames) =>
        item.SubjectKind == ReportSubjectKind.Listing
            ? listingTitles.GetValueOrDefault(item.SubjectId, "Listing")
            : profileNames.GetValueOrDefault(item.SubjectId, "Member profile");
}

public sealed record ReportSubmissionResult(
    bool Accepted,
    string? Error = null,
    Guid? CaseId = null,
    Guid? ReportId = null,
    bool Forbidden = false);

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
    IReadOnlyList<ModerationReportDetail> Reports);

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
