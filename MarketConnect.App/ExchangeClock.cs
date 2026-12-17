using MarketConnect.Data;

namespace MarketConnect.App;

// Closes active exchanges whose party is suspended or whose listing was removed, every minute. A failed run is logged
// and the next one carries on; each exchange closes in its own transaction, so a retried run sends no duplicate alerts.
public sealed class ExchangeClock(IServiceScopeFactory scopes, TimeProvider time, ILogger<ExchangeClock> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), time);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ExchangeWorkflow>().SweepAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(ex, "Unable to sweep exchanges. Retrying next minute.");
            }
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                if (scope.ServiceProvider.GetService<ReviewWorkflow>() is { } reviews)
                    await reviews.SweepAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(ex, "Unable to sweep reviews. Retrying next minute.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
