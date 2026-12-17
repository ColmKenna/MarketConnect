using MarketConnect.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages;

public sealed class LocationModel(SharingProfiles profiles, MarketConnectDbContext db) : PageModel
{
    public IActionResult OnGet() => RedirectToPage("/Index");

    public async Task<IActionResult> OnPostAsync(string? town, CancellationToken ct)
    {
        var owner = await profiles.EnsureAsync(User, ct);
        if (owner == null) return Forbid();
        var locality = Localities.Find(town);
        if (locality == null && !string.IsNullOrWhiteSpace(town))
            TempData["LocationError"] = "Choose a recognised town and county. Your location is unchanged.";
        else
        {
            owner.LocalityId = locality?.Id;
            await db.SaveChangesAsync(ct);
            TempData["LocationSaved"] = "Location updated.";
        }
        return RedirectToPage("/Profile", new { id = owner.Id });
    }

    public async Task<IActionResult> OnPostDismissAsync(string? back, CancellationToken ct)
    {
        var owner = await profiles.EnsureAsync(User, ct);
        if (owner == null) return Forbid();
        owner.LocationPromptDismissed = true;
        await db.SaveChangesAsync(ct);
        return Url.IsLocalUrl(back) ? LocalRedirect(back) : RedirectToPage("/Index");
    }
}
