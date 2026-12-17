using MarketConnect.Data;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App;

public sealed class DraftCleanup(IServiceScopeFactory scopes, TimeProvider clock, ILogger<DraftCleanup> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15), clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<MarketConnectDbContext>();
                var now = clock.GetUtcNow();
                await db.ListingPhotos.Where(p => p.ListingId == null && p.Expires <= now)
                    .ExecuteDeleteAsync(stoppingToken);
            }
            catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex))
            {
                logger.LogWarning(ex, "Could not purge expired draft photographs. Will retry next cycle");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
