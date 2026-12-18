using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

public sealed partial class ExchangeWorkflow
{
    // AgreedProposalId stays fixed once the first party confirms. Keeping Agreed preserves the hold and cancellation.
    // The second confirmation completes produce, and starts the loan of an item.
    public Task<ExchangeActionResult> ConfirmHandoverAsync(Guid memberId, Guid exchangeId, Guid version,
        CancellationToken ct = default) =>
        db.AtomicAsync(async () =>
        {
            // Match request acceptance's listing-before-exchange order. The initial lookup only locates
            // the listing. ActAsync rechecks membership and state under the exchange lock.
            var listingId = await db.Exchanges
                .Where(e => e.Id == exchangeId && (e.SharerId == memberId || e.SeekerId == memberId))
                .Select(e => (Guid?)e.ListingId).SingleOrDefaultAsync(ct);
            if (listingId == null) return ExchangeActionResult.Of(ExchangeActionOutcome.NotFound);
            var listing = await db.Listings
                .FromSql($"SELECT * FROM Listings WITH (UPDLOCK) WHERE Id = {listingId.Value}")
                .SingleAsync(ct);
            if (await ActAsync(memberId, exchangeId, ct, windDown: true) is not { } acting)
                return ExchangeActionResult.Of(ExchangeActionOutcome.NotFound);
            if (acting.Refusal is { } refusal) return ExchangeActionResult.Of(refusal);

            var exchange = acting.Exchange;
            if (CheckConfirmation(exchange, listing, memberId, version) is { } result) return result;
            var returnBy = await db.TermsProposals.Where(p => p.Id == exchange.AgreedProposalId)
                .Select(p => p.ReturnBy).SingleAsync(ct);
            // M7 requires a return-by date for items. An older agreement without one can't start a loan.
            if (listing.Kind == OfferKind.Item && returnBy == null)
                return ExchangeActionResult.Invalid(["Agree a return-by date before confirming the handover."]);

            var now = Now;
            if (exchange.FirstConfirmedById != null || exchange.FirstConfirmedAt != null)
            {
                if (exchange.FirstConfirmedById != acting.CounterpartyId || exchange.FirstConfirmedAt == null)
                    return ExchangeActionResult.Of(ExchangeActionOutcome.Changed);
                if (listing.Kind == OfferKind.Item)
                {
                    StartLoan(acting, now, returnBy!.Value);
                    return ExchangeActionResult.Of(ExchangeActionOutcome.Done);
                }

                exchange.State = ExchangeState.Completed;
                exchange.EndedAt = now;
                exchange.Version = Guid.NewGuid();
                listing.CollectedAt = now;
                listing.Version = Guid.NewGuid();
                db.Add(Alert(acting.CounterpartyId, exchangeId,
                    $"Collection completed for “{acting.Title}”. Both of you have confirmed.", seen: false));
                return ExchangeActionResult.Of(ExchangeActionOutcome.Done);
            }

            exchange.FirstConfirmedById = memberId;
            exchange.FirstConfirmedAt = now;
            exchange.Version = Guid.NewGuid();
            await db.TermsProposals.Where(p => p.ExchangeId == exchangeId && p.State == ProposalState.Pending)
                .ForEachAsync(p => { p.State = ProposalState.Withdrawn; p.RespondedAt = now; }, ct);
            db.Add(Alert(acting.CounterpartyId, exchangeId,
                $"Please confirm {HandoverWord(acting.Kind)} of “{acting.Title}”. {acting.ActorName} has confirmed.", seen: false));
            return ExchangeActionResult.Of(ExchangeActionOutcome.Done);
        });

    private static bool IsAwaitingHandover(Exchange exchange, Listing listing) =>
        exchange.State == ExchangeState.Agreed && exchange.AgreedProposalId != null &&
        exchange.ListingId == listing.Id && listing.CollectedAt == null;

    private static bool StillNeedsHandoverReminder(Exchange exchange, Guid firstConfirmerId, DateTimeOffset cutoff) =>
        exchange.State == ExchangeState.Agreed && exchange.FirstConfirmedById == firstConfirmerId &&
        exchange.FirstConfirmedAt is { } at && at <= cutoff && exchange.HandoverReminderAt == null;

    // Produce is collected. An item is handed over, and comes back later.
    private static string HandoverWord(OfferKind kind) => kind == OfferKind.Item ? "handover" : "collection";

    private async Task RemindOutstandingAsync(CancellationToken ct)
    {
        var cutoff = Now.AddHours(-24);
        var due = await db.Exchanges.Where(e => e.State == ExchangeState.Agreed &&
                e.FirstConfirmedAt <= cutoff && e.HandoverReminderAt == null)
            .OrderBy(e => e.FirstConfirmedAt).ThenBy(e => e.Id)
            .Select(e => new { e.Id, e.FirstConfirmedById }).Take(SweepBatch).ToListAsync(ct);

        foreach (var row in due)
        {
            // A cancellation, forced closure or another sweep may have won since the batch was read.
            await db.AtomicAsync(async () =>
            {
                if (row.FirstConfirmedById is not { } first ||
                    await ActAsync(first, row.Id, ct) is not { Refusal: null } acting)
                    return false;
                var exchange = acting.Exchange;
                if (!StillNeedsHandoverReminder(exchange, first, cutoff))
                    return false;

                exchange.HandoverReminderAt = Now;
                db.Add(Alert(acting.CounterpartyId, row.Id,
                    $"Reminder to confirm {HandoverWord(acting.Kind)} of “{acting.Title}”.", seen: false));
                return true;
            });
        }
    }

    private static ExchangeActionResult? CheckConfirmation(Exchange exchange, Listing listing, Guid memberId, Guid version)
    {
        if (!IsAwaitingHandover(exchange, listing))
            return ExchangeActionResult.Of(ExchangeActionOutcome.NotFound);
        if (exchange.FirstConfirmedById == memberId) return ExchangeActionResult.Of(ExchangeActionOutcome.Done);
        if (exchange.Version != version)
            return ExchangeActionResult.Of(ExchangeActionOutcome.Changed);
        return null;
    }
}
