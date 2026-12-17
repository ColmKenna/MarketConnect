using System.Globalization;
using MarketConnect.Domain;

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
}
