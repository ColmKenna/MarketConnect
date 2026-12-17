using System.Data;
using MarketConnect.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MarketConnect.Data;

public sealed class ReviewInput
{
    public int? Overall { get; set; }
    public int? Communication { get; set; }
    public int? Punctuality { get; set; }
    public int? Respect { get; set; }
    public int? Accuracy { get; set; }
    public int? Quality { get; set; }
    public int? ItemCondition { get; set; }
    public string? Feedback { get; set; }
}

public enum ReviewOutcome { Saved, NotFound, Invalid, Conflict, Closed }

public sealed record ReviewFieldError(string Field, string Message);

public sealed record AspectAverage(string Label, double Average, int Count);

public sealed record ReputationSummary(int ReviewCount, double OverallAverage, IReadOnlyList<AspectAverage> Aspects)
{
    public static ReputationSummary Empty { get; } = new(0, 0, []);

    public string SummaryText => ReviewCount == 0
        ? "No reviews yet"
        : $"{OverallAverage:0.#} out of 5 from {ReviewCount} {(ReviewCount == 1 ? "review" : "reviews")}";
}

public sealed record PublishedReviewItem
{
    public Guid Id { get; init; }
    public Guid ExchangeId { get; init; }
    public Guid AuthorId { get; init; }
    public string? AuthorName { get; init; }
    public ReviewRole AuthorRole { get; init; }
    public required string ListingTitle { get; init; }
    public int Overall { get; init; }
    public int? Communication { get; init; }
    public int? Punctuality { get; init; }
    public int? Respect { get; init; }
    public int? Accuracy { get; init; }
    public int? Quality { get; init; }
    public required string Feedback { get; init; }
    public DateTimeOffset PublishedAt { get; init; }
    public DateTimeOffset? EditedAt { get; init; }
}

public sealed record PublishedReviewPage(
    ReputationSummary Summary,
    IReadOnlyList<PublishedReviewItem> Items,
    int Page,
    int PageSize,
    int TotalCount)
{
    public int TotalPages => TotalCount == 0 ? 1 : (TotalCount + PageSize - 1) / PageSize;
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
}

// Read model for one party's private review page. Only ever includes the viewing member's own review.
public sealed record ReviewView
{
    public Guid ExchangeId { get; init; }
    public required string ListingTitle { get; init; }
    public Guid AuthorId { get; init; }
    public string? AuthorName { get; init; }
    public Guid RecipientId { get; init; }
    public string? RecipientName { get; init; }
    public ReviewRole AuthorRole { get; init; }
    public bool IsSeeker => AuthorRole == ReviewRole.Seeker;
    public OfferKind Kind { get; init; }
    public DateTimeOffset CompletedAt { get; init; }
    public DateTimeOffset Deadline { get; init; }
    public bool WindowClosed { get; init; }
    public SharingReview? Own { get; init; }
}

public sealed class ReviewWorkflow(MarketConnectDbContext db, TimeProvider time, ILogger<ReviewWorkflow> log)
{
    public const int SweepBatch = 200;
    public const int ProfilePageSize = 10;
    public DateTimeOffset Now => time.GetUtcNow();

    public async Task<ReviewView?> LoadAsync(Guid memberId, Guid exchangeId, CancellationToken ct = default)
    {
        var row = await (
            from e in db.Exchanges.AsNoTracking()
            join l in db.Listings on e.ListingId equals l.Id
            from seeker in db.Profiles.Where(p => p.Id == e.SeekerId).DefaultIfEmpty()
            from sharer in db.Profiles.Where(p => p.Id == e.SharerId).DefaultIfEmpty()
            from own in db.SharingReviews.Where(r => r.ExchangeId == e.Id && r.AuthorId == memberId).DefaultIfEmpty()
            where e.Id == exchangeId &&
                  (e.SeekerId == memberId || e.SharerId == memberId) &&
                  e.State == ExchangeState.Completed &&
                  e.EndedAt != null
            select new
            {
                e.Id,
                ListingTitle = l.Title,
                l.Kind,
                IsSeeker = e.SeekerId == memberId,
                AuthorId = memberId,
                AuthorName = e.SeekerId == memberId
                    ? (seeker == null ? null : seeker.ProfileName)
                    : (sharer == null ? null : sharer.ProfileName),
                AuthorSuspended = e.SeekerId == memberId
                    ? (seeker == null || seeker.Suspended)
                    : (sharer == null || sharer.Suspended),
                RecipientId = e.SeekerId == memberId ? e.SharerId : e.SeekerId,
                RecipientName = e.SeekerId == memberId
                    ? (sharer == null ? null : sharer.ProfileName)
                    : (seeker == null ? null : seeker.ProfileName),
                CompletedAt = e.EndedAt!.Value,
                Own = own
            }).SingleOrDefaultAsync(ct);

        if (row == null || row.AuthorSuspended) return null;
        var deadline = row.CompletedAt + ExchangeRules.ReviewWindow;
        return new ReviewView
        {
            ExchangeId = row.Id,
            ListingTitle = row.ListingTitle,
            AuthorId = row.AuthorId,
            AuthorName = row.AuthorName,
            RecipientId = row.RecipientId,
            RecipientName = row.RecipientName,
            AuthorRole = row.IsSeeker ? ReviewRole.Seeker : ReviewRole.Sharer,
            Kind = row.Kind,
            CompletedAt = row.CompletedAt,
            Deadline = deadline,
            WindowClosed = Now >= deadline,
            Own = row.Own
        };
    }

    // Only the Seeker rates the listing: accuracy, and then quality for produce or condition for a lent item.
    public static IReadOnlyList<ReviewFieldError> Validate(ReviewInput input, bool isSeeker, OfferKind kind)
    {
        List<ReviewFieldError> errors = [];
        if (input.Overall is not (>= ExchangeRules.ReviewMinScore and <= ExchangeRules.ReviewMaxScore))
            errors.Add(new(nameof(ReviewInput.Overall), "Overall experience must be between 1 and 5 stars."));

        ValidateOptional(errors, nameof(ReviewInput.Communication), "Communication", input.Communication);
        ValidateOptional(errors, nameof(ReviewInput.Punctuality), "Punctuality", input.Punctuality);
        ValidateOptional(errors, nameof(ReviewInput.Respect), "Friendliness and respect", input.Respect);

        if (!isSeeker)
        {
            if (input.Accuracy != null)
                errors.Add(new(nameof(ReviewInput.Accuracy), "Only the Seeker can rate accuracy of listing description."));
            if (input.Quality != null)
                errors.Add(new(nameof(ReviewInput.Quality), "Only the Seeker can rate quality and condition of produce."));
            if (input.ItemCondition != null)
                errors.Add(new(nameof(ReviewInput.ItemCondition), "Only the Seeker can rate condition of the item."));
        }
        else
        {
            ValidateOptional(errors, nameof(ReviewInput.Accuracy), "Accuracy of listing description", input.Accuracy);
            if (kind == OfferKind.Produce)
            {
                ValidateOptional(errors, nameof(ReviewInput.Quality), "Quality and condition of produce", input.Quality);
                if (input.ItemCondition != null)
                    errors.Add(new(nameof(ReviewInput.ItemCondition), "Condition of the item applies only to lent items."));
            }
            else
            {
                ValidateOptional(errors, nameof(ReviewInput.ItemCondition), "Condition of the item", input.ItemCondition);
                if (input.Quality != null)
                    errors.Add(new(nameof(ReviewInput.Quality), "Quality and condition applies only to produce."));
            }
        }

        var text = input.Feedback?.Trim() ?? "";
        if (text.Length is 0 or > ExchangeRules.ReviewFeedbackMaxLength)
            errors.Add(new(nameof(ReviewInput.Feedback), $"Enter 1 to {ExchangeRules.ReviewFeedbackMaxLength} characters of feedback."));

        return errors;
    }

    private static void ValidateOptional(List<ReviewFieldError> errors, string field, string label, int? score)
    {
        if (score is { } value && value is < ExchangeRules.ReviewMinScore or > ExchangeRules.ReviewMaxScore)
            errors.Add(new(field, $"{label} must be between 1 and 5 stars."));
    }

    public async Task<ReviewOutcome> SaveAsync(Guid memberId, Guid exchangeId, Guid? expectedVersion,
        ReviewInput input, CancellationToken ct = default)
    {
        try
        {
            return await AtomicAsync(async () =>
            {
                var exchange = await db.Exchanges
                    .FromSql($"SELECT * FROM Exchanges WITH (UPDLOCK) WHERE Id = {exchangeId}")
                    .SingleOrDefaultAsync(ct);
                if (exchange == null || (exchange.SeekerId != memberId && exchange.SharerId != memberId))
                    return ReviewOutcome.NotFound;

                var kind = await db.Listings.AsNoTracking()
                    .Where(l => l.Id == exchange.ListingId)
                    .Select(l => l.Kind)
                    .SingleAsync(ct);
                if (!ExchangeRules.ReviewEligible(exchange.State, exchange.EndedAt))
                    return ReviewOutcome.NotFound;

                var activeAuthor = await db.Profiles.AsNoTracking()
                    .AnyAsync(p => p.Id == memberId && !p.Suspended, ct);
                if (!activeAuthor) return ReviewOutcome.NotFound;

                var existing = await db.SharingReviews
                    .SingleOrDefaultAsync(r => r.ExchangeId == exchangeId && r.AuthorId == memberId, ct);

                var now = Now;
                var deadline = exchange.EndedAt!.Value + ExchangeRules.ReviewWindow;
                if (VersionOrDeadlineOutcome(existing, expectedVersion, now, deadline) is { } refused)
                    return refused;

                var isSeeker = exchange.SeekerId == memberId;
                if (Validate(input, isSeeker, kind).Count > 0) return ReviewOutcome.Invalid;

                if (existing == null)
                    await AddFirstReviewAsync(exchange, memberId, input, isSeeker, now, ct);
                else
                    UpdateReview(existing, input, isSeeker, now);

                return ReviewOutcome.Saved;
            }, ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ReviewOutcome.Conflict;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return ReviewOutcome.Conflict;
        }
    }

    // Version and deadline are decided before validation: a stale version is a conflict whatever the input,
    // and only a first submission is refused once the window has closed.
    private static ReviewOutcome? VersionOrDeadlineOutcome(SharingReview? existing, Guid? expectedVersion,
        DateTimeOffset now, DateTimeOffset deadline)
    {
        if (existing != null)
            return expectedVersion != existing.Version ? ReviewOutcome.Conflict : null;
        if (expectedVersion != null) return ReviewOutcome.Conflict;
        return now >= deadline ? ReviewOutcome.Closed : null;
    }

    // The second party's submission publishes both reviews and releases the exchange at the same instant.
    private async Task AddFirstReviewAsync(Exchange exchange, Guid memberId, ReviewInput input, bool isSeeker,
        DateTimeOffset now, CancellationToken ct)
    {
        var other = await db.SharingReviews
            .SingleOrDefaultAsync(r => r.ExchangeId == exchange.Id && r.AuthorId != memberId, ct);
        DateTimeOffset? publishedAt = null;
        if (other != null)
        {
            publishedAt = now;
            if (other.PublishedAt == null) other.PublishedAt = now;
            if (exchange.ReviewsReleasedAt == null) exchange.ReviewsReleasedAt = now;
        }

        var review = new SharingReview
        {
            ExchangeId = exchange.Id,
            AuthorId = memberId,
            RecipientId = isSeeker ? exchange.SharerId : exchange.SeekerId,
            AuthorRole = isSeeker ? ReviewRole.Seeker : ReviewRole.Sharer,
            Feedback = input.Feedback!.Trim(),
            SubmittedAt = now,
            UpdatedAt = now,
            PublishedAt = publishedAt,
            Version = Guid.NewGuid()
        };
        ApplyScores(review, input, isSeeker);
        db.SharingReviews.Add(review);
    }

    private static void UpdateReview(SharingReview existing, ReviewInput input, bool isSeeker, DateTimeOffset now)
    {
        ApplyScores(existing, input, isSeeker);
        existing.Feedback = input.Feedback!.Trim();
        existing.UpdatedAt = now;
        if (existing.PublishedAt != null) existing.EditedAt = now;
        existing.Version = Guid.NewGuid();
    }

    // Accuracy, quality and item condition are the seeker's to give; a sharer's review never carries them.
    private static void ApplyScores(SharingReview review, ReviewInput input, bool isSeeker)
    {
        review.Overall = input.Overall!.Value;
        review.Communication = input.Communication;
        review.Punctuality = input.Punctuality;
        review.Respect = input.Respect;
        review.Accuracy = isSeeker ? input.Accuracy : null;
        review.Quality = isSeeker ? input.Quality : null;
        review.ItemCondition = isSeeker ? input.ItemCondition : null;
    }

    public async Task<ReputationSummary> SummaryForAsync(Guid recipientId, CancellationToken ct = default)
    {
        var map = await SummariesForAsync([recipientId], ct);
        return map.GetValueOrDefault(recipientId, ReputationSummary.Empty);
    }

    // Batched published-only reputation summary for one or more members. Skipped optional scores are never averaged as zero.
    public async Task<Dictionary<Guid, ReputationSummary>> SummariesForAsync(
        IReadOnlyCollection<Guid> recipientIds, CancellationToken ct = default)
    {
        if (recipientIds.Count == 0) return [];
        var ids = recipientIds.Distinct().ToArray();
        var grouped = await db.SharingReviews.AsNoTracking()
            .Where(r => ids.Contains(r.RecipientId) && r.PublishedAt != null)
            .GroupBy(r => r.RecipientId)
            .Select(g => new
            {
                RecipientId = g.Key,
                ReviewCount = g.Count(),
                OverallAvg = g.Average(r => (double)r.Overall),
                CommCount = g.Count(r => r.Communication != null),
                CommAvg = g.Average(r => (double?)r.Communication),
                PunctCount = g.Count(r => r.Punctuality != null),
                PunctAvg = g.Average(r => (double?)r.Punctuality),
                RespectCount = g.Count(r => r.Respect != null),
                RespectAvg = g.Average(r => (double?)r.Respect),
                AccCount = g.Count(r => r.Accuracy != null),
                AccAvg = g.Average(r => (double?)r.Accuracy),
                QualCount = g.Count(r => r.Quality != null),
                QualAvg = g.Average(r => (double?)r.Quality),
                ConditionCount = g.Count(r => r.ItemCondition != null),
                ConditionAvg = g.Average(r => (double?)r.ItemCondition)
            })
            .ToListAsync(ct);

        var result = new Dictionary<Guid, ReputationSummary>(grouped.Count);
        foreach (var row in grouped)
        {
            List<AspectAverage> aspects = [];
            if (row.CommCount > 0 && row.CommAvg is { } ca) aspects.Add(new("Communication", ca, row.CommCount));
            if (row.PunctCount > 0 && row.PunctAvg is { } pa) aspects.Add(new("Punctuality", pa, row.PunctCount));
            if (row.RespectCount > 0 && row.RespectAvg is { } ra) aspects.Add(new("Friendliness and respect", ra, row.RespectCount));
            if (row.AccCount > 0 && row.AccAvg is { } aa) aspects.Add(new("Accuracy of listing description", aa, row.AccCount));
            if (row.QualCount > 0 && row.QualAvg is { } qa) aspects.Add(new("Quality and condition of produce", qa, row.QualCount));
            if (row.ConditionCount > 0 && row.ConditionAvg is { } ia) aspects.Add(new("Condition of items lent", ia, row.ConditionCount));
            result[row.RecipientId] = new ReputationSummary(row.ReviewCount, row.OverallAvg, aspects);
        }
        return result;
    }

    // Published-only paged reviews for a member's profile. Resolves author display name dynamically so erased profiles show Former member.
    public async Task<PublishedReviewPage> PublishedForAsync(Guid recipientId, int page = 1,
        int pageSize = ProfilePageSize, CancellationToken ct = default)
    {
        var size = Math.Clamp(pageSize, 1, 50);
        var current = Math.Clamp(page, 1, int.MaxValue / size);
        var skip = (current - 1) * size;

        var summary = await SummaryForAsync(recipientId, ct);
        if (summary.ReviewCount == 0 || skip >= summary.ReviewCount)
            return new PublishedReviewPage(summary, [], current, size, summary.ReviewCount);

        var items = await (
            from r in db.SharingReviews.AsNoTracking()
            join e in db.Exchanges on r.ExchangeId equals e.Id
            join l in db.Listings on e.ListingId equals l.Id
            from author in db.Profiles.Where(p => p.Id == r.AuthorId).DefaultIfEmpty()
            where r.RecipientId == recipientId && r.PublishedAt != null
            orderby r.PublishedAt descending, r.Id descending
            select new PublishedReviewItem
            {
                Id = r.Id,
                ExchangeId = r.ExchangeId,
                AuthorId = r.AuthorId,
                AuthorName = author == null ? null : author.ProfileName,
                AuthorRole = r.AuthorRole,
                ListingTitle = l.Title,
                Overall = r.Overall,
                Communication = r.Communication,
                Punctuality = r.Punctuality,
                Respect = r.Respect,
                Accuracy = r.Accuracy,
                Quality = r.Quality,
                Feedback = r.Feedback,
                PublishedAt = r.PublishedAt!.Value,
                EditedAt = r.EditedAt
            })
            .Skip(skip)
            .Take(size)
            .ToListAsync(ct);

        return new PublishedReviewPage(summary, items, current, size, summary.ReviewCount);
    }

    // Runs the 48-hour reminder sweep and the 14-day publication deadline sweep.
    // Each exchange runs in its own transaction so a failure on one never starves later exchanges.
    public async Task SweepAsync(CancellationToken ct = default)
    {
        await RemindDueReviewsAsync(ct);
        await ReleaseDueReviewsAsync(ct);
    }

    private async Task RemindDueReviewsAsync(CancellationToken ct)
    {
        var now = Now;
        var reminderCutoff = now - ExchangeRules.ReviewReminderDelay;
        var deadlineCutoff = now - ExchangeRules.ReviewWindow;

        var due = await (
            from e in db.Exchanges.AsNoTracking()
            where e.State == ExchangeState.Completed &&
                  e.ReviewReminderAt == null &&
                  e.ReviewsReleasedAt == null &&
                  e.EndedAt != null &&
                  e.EndedAt <= reminderCutoff &&
                  e.EndedAt > deadlineCutoff
            orderby e.EndedAt, e.Id
            select e.Id)
            .Take(SweepBatch)
            .ToListAsync(ct);

        foreach (var exchangeId in due)
        {
            try
            {
                await AtomicAsync(() => RemindLockedAsync(exchangeId, ct), ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Leave for the next sweep tick without starving later exchanges.
                log.LogError(ex, "Unable to send review reminders for exchange {ExchangeId}. Retrying next minute.",
                    exchangeId);
            }
        }
    }

    private async Task<bool> RemindLockedAsync(Guid exchangeId, CancellationToken ct)
    {
        var exchange = await db.Exchanges
            .FromSql($"SELECT * FROM Exchanges WITH (UPDLOCK) WHERE Id = {exchangeId}")
            .SingleOrDefaultAsync(ct);
        if (exchange == null || exchange.State != ExchangeState.Completed ||
            exchange.EndedAt is not { } completedAt ||
            exchange.ReviewReminderAt != null || exchange.ReviewsReleasedAt != null)
            return false;

        var now = Now;
        var remindAt = completedAt + ExchangeRules.ReviewReminderDelay;
        var deadline = completedAt + ExchangeRules.ReviewWindow;
        if (now < remindAt || now >= deadline) return false;

        var title = await db.Listings.AsNoTracking()
            .Where(l => l.Id == exchange.ListingId)
            .Select(l => l.Title)
            .SingleAsync(ct);

        var submitted = await db.SharingReviews.AsNoTracking()
            .Where(r => r.ExchangeId == exchangeId)
            .Select(r => r.AuthorId)
            .ToListAsync(ct);
        var activeParties = await db.Profiles.AsNoTracking()
            .Where(p => (p.Id == exchange.SeekerId || p.Id == exchange.SharerId) && !p.Suspended)
            .Select(p => p.Id)
            .ToListAsync(ct);

        var summary = ReminderText(title, deadline - now);
        if (summary.Length > 300) summary = summary[..300];
        foreach (var partyId in activeParties.Where(id => !submitted.Contains(id)))
        {
            db.Add(new ActivityEntry
            {
                OwnerId = partyId,
                Target = ActivityTarget.Exchange,
                TargetId = exchangeId,
                Summary = summary,
                At = now,
                Seen = false
            });
        }

        exchange.ReviewReminderAt = now;
        return true;
    }

    // A late sweep (after an outage or a backlog) must not promise the full 48 hours. Rounded down, so the
    // reminder never claims more time than is left.
    private static string ReminderText(string listingTitle, TimeSpan left)
    {
        var hours = (int)Math.Floor(left.TotalHours);
        var remaining = hours < 1 ? "Less than an hour" : $"{hours} hour{(hours == 1 ? "" : "s")}";
        return $"{remaining} left to review your exchange for “{listingTitle}”.";
    }

    private async Task ReleaseDueReviewsAsync(CancellationToken ct)
    {
        var deadlineCutoff = Now - ExchangeRules.ReviewWindow;

        var due = await (
            from e in db.Exchanges.AsNoTracking()
            where e.State == ExchangeState.Completed &&
                  e.ReviewsReleasedAt == null &&
                  e.EndedAt != null &&
                  e.EndedAt <= deadlineCutoff
            orderby e.EndedAt, e.Id
            select e.Id)
            .Take(SweepBatch)
            .ToListAsync(ct);

        foreach (var exchangeId in due)
        {
            try
            {
                await AtomicAsync(() => ReleaseLockedAsync(exchangeId, ct), ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Leave for the next sweep tick without starving later exchanges.
                log.LogError(ex, "Unable to publish reviews for exchange {ExchangeId}. Retrying next minute.",
                    exchangeId);
            }
        }
    }

    private async Task<bool> ReleaseLockedAsync(Guid exchangeId, CancellationToken ct)
    {
        var exchange = await db.Exchanges
            .FromSql($"SELECT * FROM Exchanges WITH (UPDLOCK) WHERE Id = {exchangeId}")
            .SingleOrDefaultAsync(ct);
        if (exchange == null || exchange.State != ExchangeState.Completed ||
            exchange.EndedAt is not { } completedAt ||
            exchange.ReviewsReleasedAt != null)
            return false;

        var now = Now;
        if (now < completedAt + ExchangeRules.ReviewWindow) return false;

        var reviews = await db.SharingReviews
            .Where(r => r.ExchangeId == exchangeId)
            .ToListAsync(ct);
        foreach (var review in reviews)
        {
            if (review.PublishedAt == null) review.PublishedAt = now;
        }

        exchange.ReviewsReleasedAt = now;
        return true;
    }

    private Task<T> AtomicAsync<T>(Func<Task<T>> work, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            var result = await work();
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return result;
        });
}
