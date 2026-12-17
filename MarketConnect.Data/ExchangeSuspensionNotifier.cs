using Microsoft.Extensions.Logging;

namespace MarketConnect.Data;

// Closes a suspended Member's active exchanges as soon as the suspension commits, and tells the other party of each
// item tracked to its return that it continues. The suspension has already been saved when this runs, so a failure
// here is logged rather than reported as a failed decision; the exchange clock closes anything left within a minute.
public sealed class ExchangeSuspensionNotifier(ExchangeWorkflow exchanges, ILogger<ExchangeSuspensionNotifier> log)
    : ICounterpartySuspensionNotifier
{
    public async Task NotifyAsync(Guid memberId, Guid suspensionId, CancellationToken ct)
    {
        try
        {
            await exchanges.CloseForMemberAsync(memberId, ct);
            await exchanges.AlertWindDownAsync(memberId, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "Could not close exchanges for suspension {SuspensionId}. The exchange clock will close them.",
                suspensionId);
        }
    }
}
