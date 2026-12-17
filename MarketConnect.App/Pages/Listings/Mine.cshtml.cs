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
    public Dictionary<Guid, int> OpenRequests { get; private set; } = [];
    public HashSet<Guid> PendingResubmissionIds { get; private set; } = [];
    // Listings held by an active exchange, with the due date when the hold is a loan.
    public Dictionary<Guid, DateOnly?> Holds { get; private set; } = [];
    public DateOnly Today => discovery.Today;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        var owner = await profiles.EnsureAsync(User, ct);
        if (owner == null) return Forbid();
        Offers = await Discovery.Summaries(db.Listings.AsNoTracking().Where(x => x.OwnerId == owner.Id)
            .OrderBy(x => x.Title)).ToListAsync(ct);
        PendingResubmissionIds = (await db.ModerationCases.AsNoTracking()
            .Where(x => x.SubjectOwnerId == owner.Id &&
                        x.SubjectKind == ReportSubjectKind.Listing &&
                        x.State == ModerationCaseState.PendingResubmissionReview)
            .Select(x => x.SubjectId)
            .ToListAsync(ct)).ToHashSet();
        OpenRequests = await db.ListingRequests.AsNoTracking()
            .Where(r => r.SharerId == owner.Id && r.State == RequestState.Open)
            .GroupBy(r => r.ListingId)
            .Select(g => new { ListingId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ListingId, x => x.Count, ct);
        Holds = await discovery.HoldsAsync(owner.Id, ct);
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
        if (offer.CollectedAt != null)
            TempData["Notice"] = "This produce was collected. The listing is closed.";
        else if (offer.ModerationStatus != ListingModerationStatus.None || offer.SuspensionHidden)
            TempData["Notice"] = "This offer cannot be changed while under moderation or suspension.";
        else if (await db.Exchanges.AnyAsync(e => e.ListingId == id && e.State == ExchangeState.OnLoan, ct))
            TempData["Notice"] = "The item is on loan, so the loan manages its availability.";
        else if (offer.Expired(Today) || version != offer.Version)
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
