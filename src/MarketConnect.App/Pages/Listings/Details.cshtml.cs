using MarketConnect.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Pages.Listings;

[AllowAnonymous]
public sealed class DetailsModel(Discovery discovery, SharingProfiles profiles, ExchangeWorkflow exchanges,
    ReviewWorkflow? reviews = null) : PageModel
{
    public OfferView? Result { get; private set; }
    public string? Back { get; private set; }
    // Set when an active exchange holds the listing: it stays visible but can't be requested.
    public ListingHold? Hold { get; private set; }

    public async Task OnGetAsync(Guid id, int? origin, string? back, CancellationToken ct)
    {
        Back = back;
        // Unlike search, details still show a held listing. A paused one stays hidden.
        var offer = await Discovery.Summaries(discovery.Current.Where(x => !x.Paused && x.Id == id)).SingleOrDefaultAsync(ct);
        if (offer == null) { Response.StatusCode = 404; return; }
        Hold = await exchanges.HoldAsync(id, ct);
        var reputation = reviews == null ? null : await reviews.SummaryForAsync(offer.OwnerId, ct);
        var viewer = User.Identity?.IsAuthenticated == true ? await profiles.EnsureAsync(User, ct) : null;
        Result = new(offer, discovery.Today, Localities.Get(origin ?? viewer?.LocalityId), viewer, Detail: true)
            { Held = Hold != null, OnLoanUntil = Hold is { OnLoan: true } ? Hold.ExpectedBack : null, Reputation = reputation, HeadingLevel = 1 };
    }
}
