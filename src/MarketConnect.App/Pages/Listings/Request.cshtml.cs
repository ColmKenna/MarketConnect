using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Pages.Listings;

// Inside the folder-wide authorization convention: Visitors are challenged and return here after sign-in.
public sealed class RequestModel(SharingProfiles profiles, Discovery discovery, RequestWorkflow requests,
    ReviewWorkflow reviews, ExchangeWorkflow exchanges, MarketConnectDbContext db, ILogger<RequestModel> logger) : PageModel
{
    [BindProperty] public string? Purpose { get; set; }
    [BindProperty] public DateOnly? From { get; set; }
    [BindProperty] public DateOnly? Until { get; set; }
    [BindProperty] public int WindowDays { get; set; } = RequestRules.DefaultWindowDays;
    [BindProperty] public Guid ListingVersion { get; set; }

    public OfferView? Listing { get; private set; }
    public Guid? ExistingRequestId { get; private set; }
    public string? Notice { get; private set; }
    public string? Blocked { get; private set; }
    // A loan the Seeker borrowed that is overdue. New requests wait until it is returned or extended.
    public OverdueLoan? Overdue { get; private set; }
    public bool SaveFailed { get; private set; }
    public DateOnly Today => discovery.Today;
    // After a failed save the form stays visible with the Seeker's input, even if the listing can't be reloaded.
    public bool ShowForm => (Listing != null || SaveFailed) && Blocked == null && ExistingRequestId == null;

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } seeker) return Forbid();
        if (!await LoadAsync(id, seeker, ct)) return Page();
        ListingVersion = Listing!.Offer.Version;
        ExistingRequestId = await db.ListingRequests.AsNoTracking()
            .Where(r => r.ListingId == id && r.SeekerId == seeker.Id && r.State == RequestState.Open)
            .Select(r => (Guid?)r.Id).SingleOrDefaultAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id, CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } seeker) return Forbid();
        SubmitResult result;
        try
        {
            result = await requests.SubmitAsync(seeker.Id, id, ListingVersion,
                new RequestInput(Purpose, From, Until, WindowDays), ct);
        }
        catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex))
        {
            logger.LogError(ex, "Could not save a listing request");
            await TryLoadAfterFailureAsync(id, seeker, ct);
            SaveFailed = true;
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Page();
        }

        switch (result.Outcome)
        {
            case SubmitOutcome.Created:
                TempData["Notice"] = "Request sent.";
                return RedirectToPage("/Requests/Details", new { id = result.RequestId });
            case SubmitOutcome.Duplicate:
                TempData["Notice"] = "You already have an open request for this listing.";
                return RedirectToPage("/Requests/Details", new { id = result.RequestId });
            case SubmitOutcome.Unavailable:
                Response.StatusCode = StatusCodes.Status404NotFound;
                return Page();
            case SubmitOutcome.Ineligible:
            case SubmitOutcome.Overdue:
                await LoadAsync(id, seeker, ct);
                Blocked ??= "Your account can't request listings right now.";
                return Page();
            case SubmitOutcome.Changed:
                if (!await LoadAsync(id, seeker, ct)) return Page();
                ListingVersion = Listing!.Offer.Version;
                ModelState.Remove(nameof(ListingVersion));
                Notice = "This listing was updated. Check the details and submit again.";
                return Page();
            default:
                ModelState.AddFieldErrors(result.FieldErrors.Count > 0
                    ? result.FieldErrors
                    : result.Errors.Select(error => new FieldError("", error)));
                await LoadAsync(id, seeker, ct);
                return Page();
        }
    }

    // Returns false when the listing can't be requested, leaving the "no longer available" state.
    private async Task<bool> LoadAsync(Guid id, SharingProfile seeker, CancellationToken ct)
    {
        var offer = await Discovery.Summaries(discovery.Requestable.Where(x => x.Id == id))
            .SingleOrDefaultAsync(ct);
        if (offer == null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return false;
        }
        Listing = new OfferView(offer, Today, Localities.Get(seeker.LocalityId), seeker)
        {
            Reputation = await reviews.SummaryForAsync(offer.OwnerId, ct)
        };
        if (offer.OwnerId == seeker.Id) Blocked = "This is your listing, so you can't request it.";
        else if ((await exchanges.OverdueForMemberAsync(seeker.Id, ct)).FirstOrDefault(l => l.Borrowed) is { } overdue)
        {
            Overdue = overdue;
            Blocked = $"Resolve your overdue loan of “{overdue.ListingTitle}” before sending new requests. " +
                      "You can send requests again once the Sharer confirms its return or extends the loan.";
        }
        return true;
    }

    private async Task TryLoadAfterFailureAsync(Guid id, SharingProfile seeker, CancellationToken ct)
    {
        try { await LoadAsync(id, seeker, ct); }
        catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex)) { Listing = null; }
    }
}
