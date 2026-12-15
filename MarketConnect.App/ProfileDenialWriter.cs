using System.Transactions;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App;

public sealed class ProfileDenialWriter(DbContextOptions<MarketConnectDbContext> options, TimeProvider clock,
    ILogger<ProfileDenialWriter> logger)
{
    public async Task<PrivacyResult> RecordAsync(Guid actor, Guid target)
    {
        try
        {
            // A rollback or disconnect in the request must not discard a denial.
            using var suppression = new TransactionScope(TransactionScopeOption.Suppress,
                TransactionScopeAsyncFlowOption.Enabled);
            await using var audit = new MarketConnectDbContext(options);
            audit.ProfileWriteDenials.Add(new ProfileWriteDenial
            {
                ActorProfileId = actor, TargetProfileId = target, OccurredUtc = clock.GetUtcNow()
            });
            await audit.SaveChangesAsync(CancellationToken.None);
            suppression.Complete();
            return PrivacyResult.Denied;
        }
        catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex) || ex is TransactionException)
        {
            logger.LogCritical(ex, "Failed to audit denied privacy change by {Actor} on {Target}", actor, target);
            return PrivacyResult.Unavailable;
        }
    }
}
