using System.Security.Claims;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App;

public enum PrivacyResult { Saved, Denied, Unavailable, SaveFailed }

public sealed class ProfilePrivacy(SharingProfiles profiles, MarketConnectDbContext db,
    TimeProvider clock, ILogger<ProfilePrivacy> logger)
{
    public async Task<PrivacyResult> ChangeAsync(ClaimsPrincipal member, Guid target, bool isPrivate,
        CancellationToken ct)
    {
        var actor = await profiles.EnsureAsync(member, ct);
        if (actor == null) return PrivacyResult.Unavailable;
        if (actor.Id != target) return await RecordDenialAsync(actor.Id, target);

        actor.IsPrivate = isPrivate;
        try
        {
            await db.SaveChangesAsync(ct);
            return PrivacyResult.Saved;
        }
        catch (Exception ex) when (ex is DbUpdateException or SqlException or InvalidOperationException)
        {
            logger.LogError(ex, "Could not save profile privacy");
            db.Entry(actor).State = EntityState.Detached;
            return PrivacyResult.SaveFailed;
        }
    }

    private async Task<PrivacyResult> RecordDenialAsync(Guid actor, Guid target)
    {
        // No preference changes are staged on this path. Complete the audit even on disconnect.
        db.ProfileWriteDenials.Add(new ProfileWriteDenial
        {
            ActorProfileId = actor, TargetProfileId = target, OccurredUtc = clock.GetUtcNow()
        });
        try
        {
            await db.SaveChangesAsync(CancellationToken.None);
            return PrivacyResult.Denied;
        }
        catch (Exception ex) when (ex is DbUpdateException or SqlException or InvalidOperationException)
        {
            logger.LogCritical(ex, "Failed to audit denied privacy change by {Actor} on {Target}", actor, target);
            return PrivacyResult.Unavailable;
        }
    }
}
