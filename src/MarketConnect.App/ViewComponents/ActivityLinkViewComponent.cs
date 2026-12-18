using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.ViewComponents;

public sealed record ActivityLinkModel(int? Unseen, string? AriaCurrent);

public sealed class ActivityLinkViewComponent(MarketConnectDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var subject = UserClaimsPrincipal.FindFirst("sub")?.Value;
        var issuer = UserClaimsPrincipal.FindFirst("iss")?.Value;
        int? unseen = null;
        try
        {
            unseen = await db.Set<ActivityEntry>().CountAsync(x => !x.Seen &&
                db.Profiles.Any(p => p.Id == x.OwnerId && p.Subject == subject && p.Issuer == issuer),
                HttpContext.RequestAborted);
        }
        catch (Exception ex) when (ProfilePrivacy.IsStorageFailure(ex)) { }

        var ariaCurrent = string.Equals(ViewContext.RouteData.Values["page"]?.ToString(), "/Activity", StringComparison.OrdinalIgnoreCase)
            ? "page"
            : null;
        return View(new ActivityLinkModel(unseen, ariaCurrent));
    }
}
