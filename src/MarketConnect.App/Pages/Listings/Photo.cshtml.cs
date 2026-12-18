using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace MarketConnect.App.Pages.Listings;

[AllowAnonymous]
[SkipMemberSessionFreshness]
public sealed class PhotoModel : PageModel
{
    private readonly MarketConnectDbContext db;
    private readonly Discovery discovery;
    private readonly TimeProvider clock;
    private readonly HttpMemberSessionFreshness? freshness;

    [ActivatorUtilitiesConstructor]
    public PhotoModel(
        MarketConnectDbContext db,
        Discovery discovery,
        TimeProvider clock,
        HttpMemberSessionFreshness? freshness = null)
    {
        this.db = db;
        this.discovery = discovery;
        this.clock = clock;
        this.freshness = freshness;
    }

    public PhotoModel(
        MarketConnectDbContext db,
        Discovery discovery,
        SharingProfiles profiles,
        TimeProvider clock)
        : this(db, discovery, clock)
    {
    }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        var (isMember, issuer, subject) = ViewerIdentity();

        PhotoRow? row = isMember
            ? await db.ListingPhotos
                .Where(p => p.Id == id)
                .Select(p => new PhotoRow(
                    p.OwnerId,
                    p.Expires,
                    p.Listing != null,
                    p.Listing != null ? p.Listing.CollectedAt : null,
                    p.Listing != null ? p.Listing.DeletedAt : null,
                    p.Listing != null ? p.Listing.ModerationStatus : ListingModerationStatus.None,
                    p.Listing != null && p.Listing.SuspensionHidden,
                    p.Listing != null && p.Listing.Owner.Suspended,
                    p.Listing != null && p.Listing.Paused,
                    p.Listing != null ? p.Listing.SpoilBy : null,
                    p.Jpeg,
                    db.Profiles
                        .Where(v => v.Issuer == issuer && v.Subject == subject)
                        .Select(v => new ViewerRow(v.Id, v.Suspended))
                        .FirstOrDefault()))
                .SingleOrDefaultAsync(ct)
            : await db.ListingPhotos
                .Where(p => p.Id == id)
                .Select(p => new PhotoRow(
                    p.OwnerId,
                    p.Expires,
                    p.Listing != null,
                    p.Listing != null ? p.Listing.CollectedAt : null,
                    p.Listing != null ? p.Listing.DeletedAt : null,
                    p.Listing != null ? p.Listing.ModerationStatus : ListingModerationStatus.None,
                    p.Listing != null && p.Listing.SuspensionHidden,
                    p.Listing != null && p.Listing.Owner.Suspended,
                    p.Listing != null && p.Listing.Paused,
                    p.Listing != null ? p.Listing.SpoilBy : null,
                    p.Jpeg,
                    null))
                .SingleOrDefaultAsync(ct);

        if (row == null)
        {
            if (isMember && await db.Profiles.AnyAsync(v => v.Issuer == issuer && v.Subject == subject && v.Suspended, ct))
                return Redirect(Request.PathBase + "/Suspended");
            return NotFound();
        }

        if (row.Viewer?.Suspended == true)
            return Redirect(Request.PathBase + "/Suspended");

        bool isActiveUnpaused = IsActive(row);

        if (isActiveUnpaused && !row.ListingPaused)
        {
            return PublicPhoto(id, row.Jpeg);
        }

        if (!isMember)
            return NotFound();

        return await MemberPhotoAsync(row, isActiveUnpaused, ct);
    }

    private sealed record ViewerRow(Guid Id, bool Suspended);

    private sealed record PhotoRow(
        Guid OwnerId,
        DateTimeOffset? Expires,
        bool HasListing,
        DateTimeOffset? ListingCollectedAt,
        DateTimeOffset? ListingDeletedAt,
        ListingModerationStatus ListingModerationStatus,
        bool ListingSuspensionHidden,
        bool ListingOwnerSuspended,
        bool ListingPaused,
        DateOnly? ListingSpoilBy,
        byte[] Jpeg,
        ViewerRow? Viewer);

    private async Task<IActionResult> MemberPhotoAsync(PhotoRow row, bool isActiveUnpaused, CancellationToken ct)
    {
        if (freshness != null)
        {
            if (!MemberAuthentication.TryGetSession(User, out var session))
            {
                await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return NotFound();
            }

            var state = await freshness.CheckAsync(session, ct);
            if (state == MemberSessionState.Inactive)
            {
                await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return NotFound();
            }

            if (state == MemberSessionState.Unavailable)
                return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        Guid? viewerId = row.Viewer?.Id;
        bool isOwner = viewerId != null && row.OwnerId == viewerId;
        bool visible = row.HasListing
            ? isOwner || (isActiveUnpaused && row.ListingPaused)
            : isOwner && row.Expires > clock.GetUtcNow();

        return visible ? File(row.Jpeg, "image/jpeg") : NotFound();
    }

    private IActionResult PublicPhoto(Guid id, byte[] jpeg)
    {
        var etag = new EntityTagHeaderValue($"\"{id:N}\"");
        Response.Headers.CacheControl = "private, max-age=60, must-revalidate";
        Response.Headers.ETag = etag.ToString();

        var ifNoneMatch = Request.GetTypedHeaders().IfNoneMatch;
        if (ifNoneMatch != null && ifNoneMatch.Any(tag =>
                tag.Equals(EntityTagHeaderValue.Any) || etag.Compare(tag, useStrongComparison: false)))
            return StatusCode(StatusCodes.Status304NotModified);

        return File(jpeg, "image/jpeg");
    }

    private bool IsActive(PhotoRow row)
    {
        var today = discovery.Today;
        return row.HasListing
            && row.ListingCollectedAt == null
            && row.ListingDeletedAt == null
            && row.ListingModerationStatus == ListingModerationStatus.None
            && !row.ListingSuspensionHidden
            && !row.ListingOwnerSuspended
            && (row.ListingSpoilBy == null || row.ListingSpoilBy >= today);
    }

    private (bool IsMember, string? Issuer, string? Subject) ViewerIdentity()
    {
        string? issuer = User.Identity?.IsAuthenticated == true ? User.FindFirst("iss")?.Value : null;
        string? subject = User.Identity?.IsAuthenticated == true ? User.FindFirst("sub")?.Value : null;
        bool isMember = User.Identity?.IsAuthenticated == true
            && MemberAuthentication.IsMember(User)
            && !string.IsNullOrWhiteSpace(issuer)
            && !string.IsNullOrWhiteSpace(subject);
        return (isMember, issuer, subject);
    }
}
