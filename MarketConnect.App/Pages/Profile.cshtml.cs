using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages;

public sealed class ProfileModel(SharingProfiles profiles) : PageModel
{
    public ProfileSummary? Profile { get; private set; }
    public bool IsOwner { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        var owner = await profiles.EnsureAsync(User, ct);
        if (owner == null)
        {
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Page();
        }

        IsOwner = owner.Id == id;
        Profile = await profiles.ReadAsync(id, ct);
        if (Profile == null) return NotFound();
        return Page();
    }
}
