using System.Globalization;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

public sealed partial class ExchangeWorkflow
{
    // Due dates in alerts, such as "15 Jan 2027".
    private static string DueText(DateOnly date) => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    // Called under the exchange lock by the second handover confirmation of an item. The frozen agreed return-by date
    // becomes the due date. A loan starting on or after that date needs no separate reminder: this alert gives the date.
    private void StartLoan(Acting acting, DateTimeOffset now, DateOnly dueOn)
    {
        var exchange = acting.Exchange;
        exchange.State = ExchangeState.OnLoan;
        exchange.LoanStartedAt = now;
        exchange.DueOn = dueOn;
        if (Today >= dueOn) exchange.DueReminderAt = now;
        exchange.Version = Guid.NewGuid();
        var text = $"The loan of “{acting.Title}” has started. It is due back by {DueText(dueOn)}.";
        db.Add(Alert(acting.CounterpartyId, exchange.Id, text, seen: false));
        db.Add(Alert(acting.IsSharer ? exchange.SharerId : exchange.SeekerId, exchange.Id, text, seen: true));
    }

    // A new due date must be later than the current one, no earlier than today and within the handover horizon.
    public static IReadOnlyList<string> ValidateExtension(DateOnly? newDueOn, DateOnly currentDueOn, DateOnly today) =>
        ValidateExtensionFields(newDueOn, currentDueOn, today).Select(e => e.Message).ToList();

    public static IReadOnlyList<FieldError> ValidateExtensionFields(DateOnly? newDueOn, DateOnly currentDueOn, DateOnly today)
    {
        if (newDueOn is not { } due) return [new("NewDueOn", "Choose a new due date.")];
        if (due <= currentDueOn) return [new("NewDueOn", $"Choose a date later than the current due date, {DueText(currentDueOn)}.")];
        if (due < today) return [new("NewDueOn", "Choose today or a later date.")];
        return due > today.AddDays(ExchangeRules.HandoverLatestDays)
            ? [new("NewDueOn", $"Choose a date within the next {ExchangeRules.HandoverLatestDays} days.")]
            : [];
    }

    // Only the Sharer extends. The overdue flag and the reminder start again for the new date, and the Seeker is told.
    public Task<ExchangeActionResult> ExtendLoanAsync(Guid memberId, Guid exchangeId, Guid version, DateOnly? newDueOn,
        CancellationToken ct = default) =>
        OnLoanAsync(memberId, exchangeId, sharerActs: true, version, ct, acting =>
        {
            var exchange = acting.Exchange;
            var today = Today;
            if (ValidateExtensionFields(newDueOn, exchange.DueOn!.Value, today) is { Count: > 0 } errors)
                return ExchangeActionResult.Invalid(errors);
            var due = newDueOn!.Value;
            exchange.DueOn = due;
            exchange.OverdueAt = null;
            // An extension to today needs no separate reminder: this alert gives the date.
            exchange.DueReminderAt = due <= today ? Now : null;
            exchange.Version = Guid.NewGuid();
            db.Add(Alert(exchange.SeekerId, exchangeId,
                $"{acting.ActorName} extended the loan of “{acting.Title}”. It is now due back by {DueText(due)}.", seen: false));
            return ExchangeActionResult.Of(ExchangeActionOutcome.Done);
        });

    // The Seeker's record that the item was given back. It alerts the Sharer once and changes nothing else, so overdue
    // rules still apply and an open return or extension form stays current.
    public Task<ExchangeActionResult> ReportReturnAsync(Guid memberId, Guid exchangeId, CancellationToken ct = default) =>
        OnLoanAsync(memberId, exchangeId, sharerActs: false, version: null, ct, acting =>
        {
            var exchange = acting.Exchange;
            if (exchange.ReturnReportedAt != null) return ExchangeActionResult.Of(ExchangeActionOutcome.Done);
            exchange.ReturnReportedAt = Now;
            db.Add(Alert(exchange.SharerId, exchangeId,
                $"{acting.ActorName} says “{acting.Title}” has been given back. Confirm the return when you have it.", seen: false));
            return ExchangeActionResult.Of(ExchangeActionOutcome.Done);
        });

    // Only the Sharer closes a loan. Completing it ends the hold, so the listing can be requested again, and starts the
    // review window at the return. Unlike collected produce, the listing stays open.
    public Task<ExchangeActionResult> ConfirmReturnAsync(Guid memberId, Guid exchangeId, Guid version,
        CancellationToken ct = default) =>
        OnLoanAsync(memberId, exchangeId, sharerActs: true, version, ct, acting =>
        {
            var exchange = acting.Exchange;
            exchange.State = ExchangeState.Completed;
            exchange.EndedAt = Now;
            exchange.Version = Guid.NewGuid();
            db.Add(Alert(exchange.SeekerId, exchangeId,
                $"{acting.ActorName} confirmed the return of “{acting.Title}”. You can now review the exchange.", seen: false));
            return ExchangeActionResult.Of(ExchangeActionOutcome.Done);
        });

    // A loan action by the party it belongs to, on the loan's current version when one is given.
    private async Task<ExchangeActionResult> OnLoanAsync(Guid memberId, Guid exchangeId, bool sharerActs, Guid? version,
        CancellationToken ct, Func<Acting, ExchangeActionResult> act)
    {
        try
        {
            return await db.AtomicAsync(async () =>
            {
                if (await ActAsync(memberId, exchangeId, ct, windDown: true) is not { } acting || acting.IsSharer != sharerActs)
                    return ExchangeActionResult.Of(ExchangeActionOutcome.NotFound);
                if (acting.Refusal is { } refusal) return ExchangeActionResult.Of(refusal);
                if (acting.Exchange.State != ExchangeState.OnLoan) return ExchangeActionResult.Of(ExchangeActionOutcome.NotFound);
                if (version is { } seen && acting.Exchange.Version != seen)
                    return ExchangeActionResult.Of(ExchangeActionOutcome.Changed);
                return act(acting);
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return ExchangeActionResult.Of(ExchangeActionOutcome.Changed);
        }
    }
}
