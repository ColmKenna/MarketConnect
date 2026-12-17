using System.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

// NotOwner: the listing belongs to someone else. Held: an active exchange holds it, with the loan's due date when
// the hold is a loan. Closed: it was collected, deleted or removed by a Moderator, or is hidden by a suspension.
public enum DeleteListingOutcome { Deleted, NotFound, NotOwner, Held, Closed, Changed }

public sealed record DeleteListingResult(DeleteListingOutcome Outcome, Guid OwnerId = default, string Title = "",
    DateOnly? DueBack = null);

public sealed class ListingWorkflow(MarketConnectDbContext db, TimeProvider time)
{
    // Deletion is a soft delete, so exchange and request history keep the title. The listing leaves WhereCurrent, and
    // the request clock closes its open requests with the standard alert, which gives no reason.
    public Task<DeleteListingResult> DeleteAsync(Guid ownerId, Guid listingId, Guid version,
        CancellationToken ct = default) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            // The same row lock request submission and acceptance take, so an exchange either exists before this
            // check or can't start on the deleted listing.
            var listing = await db.Listings.FromSql($"SELECT * FROM Listings WITH (UPDLOCK) WHERE Id = {listingId}")
                .SingleOrDefaultAsync(ct);
            if (listing == null) return new DeleteListingResult(DeleteListingOutcome.NotFound);
            if (listing.OwnerId != ownerId)
                return new DeleteListingResult(DeleteListingOutcome.NotOwner, listing.OwnerId);
            var result = new DeleteListingResult(DeleteListingOutcome.Closed, listing.OwnerId, listing.Title);
            if (listing.CollectedAt != null || listing.DeletedAt != null || listing.SuspensionHidden
                || listing.ModerationStatus != ListingModerationStatus.None) return result;
            var hold = await db.Exchanges.AsNoTracking().Where(ExchangeRules.IsActive)
                .Where(e => e.ListingId == listingId).Select(e => new { e.DueOn }).SingleOrDefaultAsync(ct);
            if (hold != null) return result with { Outcome = DeleteListingOutcome.Held, DueBack = hold.DueOn };
            if (listing.Version != version) return result with { Outcome = DeleteListingOutcome.Changed };

            listing.DeletedAt = time.GetUtcNow();
            listing.Version = Guid.NewGuid();
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return result with { Outcome = DeleteListingOutcome.Deleted };
        });
}
