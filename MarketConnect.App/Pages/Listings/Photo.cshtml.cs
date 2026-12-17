using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Pages.Listings;

[AllowAnonymous]
public sealed class PhotoModel(MarketConnectDbContext db, Discovery discovery, SharingProfiles profiles,
    TimeProvider clock) : PageModel
{
    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        var reader = User.Identity?.IsAuthenticated == true ? await profiles.EnsureAsync(User, ct) : null;
        Guid? viewer = reader?.Id;
        var today = discovery.Today;
        var bytes = await db.ListingPhotos.Where(p => p.Id == id &&
            (p.Listing == null ? p.OwnerId == viewer && p.Expires > clock.GetUtcNow()
                : p.OwnerId == viewer || (p.Listing.CollectedAt == null && p.Listing.DeletedAt == null && p.Listing.ModerationStatus == ListingModerationStatus.None &&
                    !p.Listing.SuspensionHidden && !p.Listing.Owner.Suspended && (!p.Listing.Paused || viewer != null) &&
                    (p.Listing.SpoilBy == null || p.Listing.SpoilBy >= today))))
            .Select(p => p.Jpeg).SingleOrDefaultAsync(ct);
        return bytes == null ? NotFound() : File(bytes, "image/jpeg");
    }
}
