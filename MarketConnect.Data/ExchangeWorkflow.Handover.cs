using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

public sealed partial class ExchangeWorkflow
{
    // AgreedProposalId stays fixed once the first party confirms. Keeping Agreed preserves the hold and cancellation.
    public Task<ExchangeActionResult> ConfirmHandoverAsync(Guid memberId, Guid exchangeId, Guid version,
        CancellationToken ct = default) =>
        Atomic(async () =>
        {
            if (await ActAsync(memberId, exchangeId, ct) is not { } acting)
                return ExchangeActionResult.Of(ExchangeActionOutcome.NotFound);
            if (acting.Refusal is { } refusal) return ExchangeActionResult.Of(refusal);

            var exchange = acting.Exchange;
            if (exchange.State != ExchangeState.Agreed || exchange.AgreedProposalId == null ||
                !await db.Listings.AnyAsync(l => l.Id == exchange.ListingId && l.Kind == OfferKind.Produce, ct))
                return ExchangeActionResult.Of(ExchangeActionOutcome.NotFound);
            if (exchange.FirstConfirmedById == memberId) return ExchangeActionResult.Of(ExchangeActionOutcome.Done);
            if (exchange.Version != version || exchange.FirstConfirmedById != null)
                return ExchangeActionResult.Of(ExchangeActionOutcome.Changed);

            var now = Now;
            exchange.FirstConfirmedById = memberId;
            exchange.FirstConfirmedAt = now;
            exchange.Version = Guid.NewGuid();
            await db.TermsProposals.Where(p => p.ExchangeId == exchangeId && p.State == ProposalState.Pending)
                .ForEachAsync(p => { p.State = ProposalState.Withdrawn; p.RespondedAt = now; }, ct);
            db.Add(Alert(acting.CounterpartyId, exchangeId,
                $"Please confirm collection of “{acting.Title}”. {acting.ActorName} has confirmed.", seen: false));
            return ExchangeActionResult.Of(ExchangeActionOutcome.Done);
        });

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
            await Atomic(async () =>
            {
                if (row.FirstConfirmedById is not { } first ||
                    await ActAsync(first, row.Id, ct) is not { Refusal: null } acting)
                    return false;
                var exchange = acting.Exchange;
                if (exchange.State != ExchangeState.Agreed || exchange.FirstConfirmedById != first ||
                    exchange.FirstConfirmedAt is not { } at || at > cutoff || exchange.HandoverReminderAt != null)
                    return false;

                exchange.HandoverReminderAt = Now;
                db.Add(Alert(acting.CounterpartyId, row.Id,
                    $"Reminder to confirm collection of “{acting.Title}”.", seen: false));
                return true;
            });
        }
    }
}
