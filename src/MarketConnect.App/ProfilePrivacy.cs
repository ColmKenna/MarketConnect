using System.Security.Claims;
using MarketConnect.Data;
using MarketConnect.Domain;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App;

public enum PrivacyResult { Saved, Denied, Unavailable, SaveFailed }

public sealed class ProfilePrivacy(SharingProfiles profiles, MarketConnectDbContext db,
    ProfileDenialWriter denials, ILogger<ProfilePrivacy> logger)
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
        if (actor.Id != target) return await denials.RecordAsync(actor.Id, target);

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
}
