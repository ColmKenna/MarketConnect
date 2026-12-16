using MarketConnect.Data;

namespace MarketConnect.App;

// Nudges and expires open requests every minute. A failed run is logged and the next one carries on; the sweep
// settles each request in its own transaction, so a retried run sends no duplicate alerts.
public sealed class RequestClock(IServiceScopeFactory scopes, TimeProvider time, ILogger<RequestClock> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), time);
        do
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<RequestWorkflow>().SweepAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(ex, "Unable to sweep listing requests. Retrying next minute.");
            }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
