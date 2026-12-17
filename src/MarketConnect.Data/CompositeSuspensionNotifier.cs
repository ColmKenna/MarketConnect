namespace MarketConnect.Data;

// The staff host's suspension hook: requests close first, as in M6, then exchanges. Each notifier logs its own
// failure and returns, so a failure closing requests still lets exchanges close.
public sealed class CompositeSuspensionNotifier(RequestSuspensionNotifier requests, ExchangeSuspensionNotifier exchanges)
    : ICounterpartySuspensionNotifier
{
    public async Task NotifyAsync(Guid memberId, Guid suspensionId, CancellationToken ct)
    {
        await requests.NotifyAsync(memberId, suspensionId, ct);
        await exchanges.NotifyAsync(memberId, suspensionId, ct);
    }
}
