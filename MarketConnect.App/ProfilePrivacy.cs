using System.Security.Claims;
using MarketConnect.Data;
using MarketConnect.Domain;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App;

public enum PrivacyResult { Saved, Denied, Unavailable, SaveFailed }

public sealed class ProfilePrivacy(SharingProfiles profiles, MarketConnectDbContext db,
    TimeProvider clock, ILogger<ProfilePrivacy> logger)
{
    public async Task<PrivacyResult> ChangeAsync(ClaimsPrincipal member, Guid target, bool isPrivate,
        CancellationToken ct)
    {
        SharingProfile? actor;
        try
        {
            actor = await profiles.EnsureAsync(member, ct);
        }
        catch (Exception ex) when (IsStorageFailure(ex))
        {
            logger.LogError(ex, "Unable to load the member's privacy preference");
            return PrivacyResult.Unavailable;
        }
        if (actor == null) return PrivacyResult.Unavailable;
        if (actor.Id != target) return await RecordDenialAsync(actor.Id, target);

        actor.IsPrivate = isPrivate;
        try
        {
            await db.SaveChangesAsync(ct);
            return PrivacyResult.Saved;
        }
        catch (Exception ex) when (IsStorageFailure(ex))
        {
            logger.LogError(ex, "Could not save profile privacy");
            db.Entry(actor).State = EntityState.Detached;
            return PrivacyResult.SaveFailed;
        }
    }

    internal static bool IsStorageFailure(Exception ex) =>
        ex is DbUpdateException or DbException or InvalidOperationException or TimeoutException;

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
        catch (Exception ex) when (IsStorageFailure(ex))
        {
            logger.LogCritical(ex, "Failed to audit denied privacy change by {Actor} on {Target}", actor, target);
            return PrivacyResult.Unavailable;
        }
    }
}
