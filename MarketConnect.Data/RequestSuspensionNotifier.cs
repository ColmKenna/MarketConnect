using Microsoft.Extensions.Logging;

namespace MarketConnect.Data;

// Closes a suspended Member's open requests as soon as the suspension commits. The suspension has already been
// saved when this runs, so a failure here is logged rather than reported as a failed decision; the request clock
// closes anything left within a minute.
public sealed class RequestSuspensionNotifier(RequestWorkflow requests, ILogger<RequestSuspensionNotifier> log)
    : ICounterpartySuspensionNotifier
{
    public async Task NotifyAsync(Guid memberId, Guid suspensionId, CancellationToken ct)
    {
        try
        {
            await requests.CloseForMemberAsync(memberId, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "Could not close requests for suspension {SuspensionId}. The request clock will close them.",
                suspensionId);
        }
    }
}
