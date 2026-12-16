using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Pages;

// Shown to a Visitor who asks to request a listing. Each choice is a plain GET, so it works from a link on
// the identity host too; the only state it sets is the protected return cookie.
[AllowAnonymous]
public sealed class JoinModel(Discovery discovery, JoinReturn join, IConfiguration configuration) : PageModel
{
    public string? Title { get; private set; }
    public Guid? ListingId { get; private set; }
    public string NotNow { get; private set; } = "/Discover";

    public async Task<IActionResult> OnGetAsync(Guid? listing, string? back, CancellationToken ct)
    {
        if (IsSignedIn && listing is { } id) return LocalRedirect(JoinReturn.RequestPathFor(id));
        await LoadAsync(listing, back, ct);
        return Page();
    }

    public async Task<IActionResult> OnGetRegisterAsync(Guid? listing, string? back, CancellationToken ct)
    {
        if (!await LoadAsync(listing, back, ct)) return Page();
        join.Set(Response, ListingId!.Value, back);
        var authority = configuration["Identity:Authority"]!.TrimEnd('/');
        return Redirect($"{authority}/Account/Register");
    }

    // The request form's own challenge brings a signed-in Member back to it. The cookie is still set, so a
    // Visitor who chooses "Create an account" on the sign-in page also returns to the form.
    public async Task<IActionResult> OnGetSignInAsync(Guid? listing, string? back, CancellationToken ct)
    {
        if (!await LoadAsync(listing, back, ct)) return Page();
        if (!IsSignedIn) join.Set(Response, ListingId!.Value, back);
        return LocalRedirect(JoinReturn.RequestPathFor(ListingId!.Value));
    }

    // "Back to browsing" on the identity host.
    public IActionResult OnGetCancel()
    {
        var target = join.Read(Request);
        JoinReturn.Clear(Response);
        return LocalRedirect(target?.Back ?? "/Discover");
    }

    private bool IsSignedIn => User.Identity?.IsAuthenticated == true;

    private async Task<bool> LoadAsync(Guid? listing, string? back, CancellationToken ct)
    {
        if (JoinReturn.IsLocal(back)) NotNow = back!;
        if (listing is { } id)
            Title = await discovery.Current.Where(x => x.Id == id && !x.Paused).Select(x => x.Title).SingleOrDefaultAsync(ct);
        if (Title == null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return false;
        }
        ListingId = listing;
        return true;
    }
}
