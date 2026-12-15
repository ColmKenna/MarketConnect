using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages;

public sealed class IndexModel(SharingProfiles profiles) : PageModel
{
    public SharingProfile? Profile { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        Profile = await profiles.EnsureAsync(User, ct);
        if (Profile == null) Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
    }
}
