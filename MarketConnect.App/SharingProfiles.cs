using System.Security.Claims;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App;

public sealed class SharingProfiles(MarketConnectDbContext db)
{
    public async Task<SharingProfile?> EnsureAsync(ClaimsPrincipal member, CancellationToken ct)
    {
        string? issuer = member.FindFirst("iss")?.Value;
        string? subject = member.FindFirst("sub")?.Value;
        string? seed = member.FindFirst("profile_name")?.Value;
        if (!MemberAuthentication.IsMember(member) || string.IsNullOrWhiteSpace(issuer)
            || string.IsNullOrWhiteSpace(subject)) return null;

        var own = db.Profiles.Where(p => p.Issuer == issuer && p.Subject == subject);
        var existing = await own.SingleOrDefaultAsync(ct);
        if (existing != null || string.IsNullOrWhiteSpace(seed)) return existing;

        var created = new SharingProfile { Issuer = issuer, Subject = subject, ProfileName = seed };
        db.Profiles.Add(created);
        try
        {
            await db.SaveChangesAsync(ct);
            return created;
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 })
        {
            db.Entry(created).State = EntityState.Detached;
            return await own.SingleAsync(ct);
        }
    }

    public Task<ProfileSummary?> ReadAsync(Guid id, CancellationToken ct) =>
        db.Profiles.Where(p => p.Id == id)
            .Select(p => new ProfileSummary(p.ProfileName, p.IsVerified, new Trust(p.IdentityApproved, p.AddressApproved, p.PreviousAddress)))
            .SingleOrDefaultAsync(ct);
}

public sealed record ProfileSummary(string ProfileName, bool IsVerified, Trust? Status = null);
