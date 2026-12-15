using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Pages.Listings;

public sealed class MineModel(SharingProfiles profiles, Discovery discovery, MarketConnectDbContext db,
    ProfileDenialWriter audit) : PageModel
{
    public List<Listing> Offers { get; private set; } = [];
    public DateOnly Today => discovery.Today;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        var owner = await profiles.EnsureAsync(User, ct);
        if (owner == null) return Forbid();
        Offers = await Discovery.Summaries(db.Listings.AsNoTracking().Where(x => x.OwnerId == owner.Id)
            .OrderBy(x => x.Title)).ToListAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id, Guid version, CancellationToken ct)
    {
        var owner = await profiles.EnsureAsync(User, ct);
        if (owner == null) return Forbid();
        var offer = await db.Listings.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (offer == null) return NotFound();
        if (offer.OwnerId != owner.Id)
        {
            await audit.RecordAsync(owner.Id, offer.OwnerId);
            return StatusCode(403);
        }
        if (offer.Expired(Today) || version != offer.Version)
            TempData["Notice"] = "This offer changed or expired. Check its current status.";
        else
        {
            offer.Paused = !offer.Paused;
            offer.Version = Guid.NewGuid();
            try { await db.SaveChangesAsync(ct); }
            catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex))
            {
                TempData["Notice"] = "Could not confirm the update. Check the current status and retry.";
            }
        }
        return RedirectToPage();
    }
}
