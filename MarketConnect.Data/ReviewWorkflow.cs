using System.Data;
using MarketConnect.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

public sealed class ReviewInput
{
    public int? Overall { get; set; }
    public int? Communication { get; set; }
    public int? Punctuality { get; set; }
    public int? Respect { get; set; }
    public int? Accuracy { get; set; }
    public int? Quality { get; set; }
    public string? Feedback { get; set; }
}

public enum ReviewOutcome { Saved, NotFound, Invalid, Conflict, Closed }

public sealed record ReviewFieldError(string Field, string Message);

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
    public DateTimeOffset CompletedAt { get; init; }
    public DateTimeOffset Deadline { get; init; }
    public bool WindowClosed { get; init; }
    public SharingReview? Own { get; init; }
}

public sealed class ReviewWorkflow(MarketConnectDbContext db, TimeProvider time)
{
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
                  l.Kind == OfferKind.Produce &&
                  e.EndedAt != null
            select new
            {
                e.Id,
                ListingTitle = l.Title,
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
            CompletedAt = row.CompletedAt,
            Deadline = deadline,
            WindowClosed = Now >= deadline,
            Own = row.Own
        };
    }

    public static IReadOnlyList<ReviewFieldError> Validate(ReviewInput input, bool isSeeker)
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
        }
        else
        {
            ValidateOptional(errors, nameof(ReviewInput.Accuracy), "Accuracy of listing description", input.Accuracy);
            ValidateOptional(errors, nameof(ReviewInput.Quality), "Quality and condition of produce", input.Quality);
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
            return await Atomic(async () =>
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
                if (!ExchangeRules.ReviewEligible(exchange.State, kind, exchange.EndedAt))
                    return ReviewOutcome.NotFound;

                var activeAuthor = await db.Profiles.AsNoTracking()
                    .AnyAsync(p => p.Id == memberId && !p.Suspended, ct);
                if (!activeAuthor) return ReviewOutcome.NotFound;

                var existing = await db.SharingReviews
                    .SingleOrDefaultAsync(r => r.ExchangeId == exchangeId && r.AuthorId == memberId, ct);

                var now = Now;
                var deadline = exchange.EndedAt!.Value + ExchangeRules.ReviewWindow;
                if (existing == null)
                {
                    if (expectedVersion != null) return ReviewOutcome.Conflict;
                    if (now >= deadline) return ReviewOutcome.Closed;
                }
                else if (expectedVersion != existing.Version)
                {
                    return ReviewOutcome.Conflict;
                }

                var isSeeker = exchange.SeekerId == memberId;
                if (Validate(input, isSeeker).Count > 0) return ReviewOutcome.Invalid;

                var feedback = input.Feedback!.Trim();
                if (existing == null)
                {
                    db.SharingReviews.Add(new SharingReview
                    {
                        ExchangeId = exchangeId,
                        AuthorId = memberId,
                        RecipientId = isSeeker ? exchange.SharerId : exchange.SeekerId,
                        AuthorRole = isSeeker ? ReviewRole.Seeker : ReviewRole.Sharer,
                        Overall = input.Overall!.Value,
                        Communication = input.Communication,
                        Punctuality = input.Punctuality,
                        Respect = input.Respect,
                        Accuracy = isSeeker ? input.Accuracy : null,
                        Quality = isSeeker ? input.Quality : null,
                        Feedback = feedback,
                        SubmittedAt = now,
                        UpdatedAt = now,
                        Version = Guid.NewGuid()
                    });
                }
                else
                {
                    existing.Overall = input.Overall!.Value;
                    existing.Communication = input.Communication;
                    existing.Punctuality = input.Punctuality;
                    existing.Respect = input.Respect;
                    existing.Accuracy = isSeeker ? input.Accuracy : null;
                    existing.Quality = isSeeker ? input.Quality : null;
                    existing.Feedback = feedback;
                    existing.UpdatedAt = now;
                    existing.Version = Guid.NewGuid();
                }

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

    private Task<T> Atomic<T>(Func<Task<T>> work, CancellationToken ct) =>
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
