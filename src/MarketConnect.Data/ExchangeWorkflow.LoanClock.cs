using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

public sealed record OverdueLoan(Guid ExchangeId, string ListingTitle, DateOnly DueOn, bool Borrowed);

public sealed partial class ExchangeWorkflow
{
    // Loans past their due date in which the Member is either party, soonest due first. Driven by loan state, so the
    // notice stays until return or extension whether or not the overdue alert was read.
    public Task<List<OverdueLoan>> OverdueForMemberAsync(Guid memberId, CancellationToken ct = default) =>
        (from e in db.Exchanges.AsNoTracking().Where(ExchangeRules.IsOverdue(Today))
         where e.SeekerId == memberId || e.SharerId == memberId
         join l in db.Listings on e.ListingId equals l.Id
         orderby e.DueOn, e.Id
         select new OverdueLoan(e.Id, l.Title, e.DueOn!.Value, e.SeekerId == memberId))
        .ToListAsync(ct);

    // One reminder to the Seeker from 00:00 Irish time on the due date, then one overdue alert to each party from 00:00
    // after it. Each is recorded once per due date under the exchange lock, so concurrent or repeated sweeps alert once.
    // Nothing escalates: an overdue loan waits for the Sharer to confirm its return or extend it.
    private async Task SweepLoansAsync(CancellationToken ct)
    {
        var today = Today;
        var due = await db.Exchanges.AsNoTracking()
            .Where(e => e.State == ExchangeState.OnLoan && e.DueOn <= today &&
                        (e.DueReminderAt == null || (e.DueOn < today && e.OverdueAt == null)))
            .OrderBy(e => e.DueOn).ThenBy(e => e.Id).Select(e => e.Id).Take(SweepBatch).ToListAsync(ct);
        foreach (var id in due) await db.AtomicAsync(() => FlagLoanAsync(id, ct));
    }

    private async Task<bool> FlagLoanAsync(Guid exchangeId, CancellationToken ct)
    {
        var exchange = await db.Exchanges.FromSql($"SELECT * FROM Exchanges WITH (UPDLOCK) WHERE Id = {exchangeId}")
            .SingleOrDefaultAsync(ct);
        // A return or extension may have committed since the batch was read.
        if (exchange is not { State: ExchangeState.OnLoan, DueOn: { } dueOn }) return false;
        var today = Today;
        if (dueOn > today) return false;
        var title = await db.Listings.Where(l => l.Id == exchange.ListingId).Select(l => l.Title).SingleAsync(ct);
        var now = Now;
        var changed = false;
        if (exchange.DueReminderAt == null)
        {
            exchange.DueReminderAt = now;
            // After clock downtime the overdue alert below replaces a reminder that is already stale.
            if (dueOn == today)
                db.Add(Alert(exchange.SeekerId, exchangeId, $"“{title}” is due back today, {DueText(dueOn)}.", seen: false));
            changed = true;
        }
        if (dueOn < today && exchange.OverdueAt == null)
        {
            exchange.OverdueAt = now;
            db.Add(Alert(exchange.SeekerId, exchangeId,
                $"“{title}” is overdue. It was due back by {DueText(dueOn)}. You can't send new requests until it's returned or the loan is extended.",
                seen: false));
            db.Add(Alert(exchange.SharerId, exchangeId,
                $"“{title}” is overdue. It was due back by {DueText(dueOn)}. You can confirm its return or extend the loan.",
                seen: false));
            changed = true;
        }
        return changed;
    }
}
