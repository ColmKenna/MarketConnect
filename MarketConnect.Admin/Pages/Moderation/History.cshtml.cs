using MarketConnect.Admin.Data;
using MarketConnect.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.Admin.Pages.Moderation;

[Authorize, RequiresSharingSchema, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class HistoryModel(UserManager<ApplicationUser> users, ModerationWorkflow workflow) : PageModel
{
    private string Actor => users.GetUserId(User) ?? throw new UnauthorizedAccessException();

    public List<ModerationHistoryItem> History { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        List<ModerationHistoryItem>? items = await workflow.GetCaseHistoryAsync(Actor, allowSysAdmin: false, ct);
        if (items == null) return StatusCode(StatusCodes.Status403Forbidden);

        History = items;
        return Page();
    }
}
