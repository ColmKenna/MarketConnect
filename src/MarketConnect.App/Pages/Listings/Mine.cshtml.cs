using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Pages.Listings;

public sealed class MineModel(SharingProfiles profiles, Discovery discovery, MarketConnectDbContext db,
    ProfileDenialWriter audit, ListingWorkflow listings) : PageModel
{
    public List<Listing> Offers { get; private set; } = [];
    public Dictionary<Guid, int> OpenRequests { get; private set; } = [];
    public HashSet<Guid> PendingResubmissionIds { get; private set; } = [];
    // Listings held by an active exchange, with the due date when the hold is a loan.
    public Dictionary<Guid, DateOnly?> Holds { get; private set; } = [];
    // The listing whose delete confirm step is open.
    public Guid? ConfirmDelete { get; private set; }
    public DateOnly Today => discovery.Today;

    // Why a held listing can't be deleted yet. The page and a refused delete post say the same thing.
    public static string DeleteBlocked(string title, DateOnly? dueBack) => dueBack is { } due
        ? $"You can delete this after “{title}” is returned (due {RequestDisplay.Date(due)})."
        : "You can delete this when the exchange ends.";

    // Collected, moderated and suspension-hidden listings have their own status and no delete action.
    public static bool Deletable(Listing offer) => offer.CollectedAt == null &&
        offer.ModerationStatus == ListingModerationStatus.None && !offer.SuspensionHidden;

    public async Task<IActionResult> OnGetAsync(Guid? confirmDelete, CancellationToken ct)
    {
        var owner = await profiles.EnsureAsync(User, ct);
        if (owner == null) return Forbid();
        ConfirmDelete = confirmDelete;
        Offers = await Discovery.Summaries(db.Listings.AsNoTracking().Where(x => x.OwnerId == owner.Id && x.DeletedAt == null)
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

    public async Task<IActionResult> OnPostDeleteAsync(Guid id, Guid version, CancellationToken ct)
    {
        var owner = await profiles.EnsureAsync(User, ct);
        if (owner == null) return Forbid();
        DeleteListingResult result;
        try { result = await listings.DeleteAsync(owner.Id, id, version, ct); }
        catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex))
        {
            TempData["Notice"] = "Could not confirm the deletion. Check the listing's current status and retry.";
            return RedirectToPage();
        }
        switch (result.Outcome)
        {
            case DeleteListingOutcome.NotFound:
                return NotFound();
            case DeleteListingOutcome.NotOwner:
                await audit.RecordAsync(owner.Id, result.OwnerId);
                return StatusCode(403);
            case DeleteListingOutcome.Held:
                TempData["Notice"] = DeleteBlocked(result.Title, result.DueBack);
                return RedirectToPage(null, null, $"delete-{id}");
            case DeleteListingOutcome.Closed:
                TempData["Notice"] = "This listing can't be deleted. Check its current status.";
                break;
            case DeleteListingOutcome.Changed:
                TempData["Notice"] = "This offer changed. Check it and try again.";
                break;
            default:
                TempData["Notice"] = $"“{result.Title}” deleted.";
                break;
        }
        return RedirectToPage();
    }
}
