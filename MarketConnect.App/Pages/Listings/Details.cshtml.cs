using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Pages.Listings;

[AllowAnonymous]
public sealed class DetailsModel(Discovery discovery, SharingProfiles profiles) : PageModel
{
    public OfferView? Result { get; private set; }
    public string? Back { get; private set; }

    public async Task OnGetAsync(Guid id, int? origin, string? back, CancellationToken ct)
    {
        Back = back;
        var offer = await Discovery.Summaries(discovery.Current.Where(x => !x.Paused && x.Id == id)).SingleOrDefaultAsync(ct);
        if (offer == null) { Response.StatusCode = 404; return; }
        var viewer = User.Identity?.IsAuthenticated == true ? await profiles.EnsureAsync(User, ct) : null;
        Result = new(offer, discovery.Today, Localities.Get(origin ?? viewer?.LocalityId), viewer, Detail: true);
    }
}
