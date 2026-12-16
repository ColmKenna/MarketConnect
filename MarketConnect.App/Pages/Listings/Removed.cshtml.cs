using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Pages.Listings;

public sealed class RemovedModel(MarketConnectDbContext db, SharingProfiles profiles, Discovery discovery) : PageModel
{
    public Listing? Offer { get; private set; }
    public bool PendingResubmission { get; private set; }
    public DateOnly Today => discovery.Today;

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        SharingProfile? owner = await profiles.EnsureAsync(User, ct);
        if (owner == null) return Forbid();

        Listing? offer = await db.Listings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, ct);
        if (offer == null) return NotFound();
        if (offer.OwnerId != owner.Id) return Forbid();
        if (offer.ModerationStatus == ListingModerationStatus.None)
            return RedirectToPage("Mine");

        Offer = offer;
        if (offer.ModerationStatus == ListingModerationStatus.SoftRemoved)
        {
            PendingResubmission = await db.ModerationCases.AnyAsync(x =>
                x.SubjectKind == ReportSubjectKind.Listing &&
                x.SubjectId == offer.Id &&
                x.State == ModerationCaseState.PendingResubmissionReview, ct);
        }

        return Page();
    }
}
