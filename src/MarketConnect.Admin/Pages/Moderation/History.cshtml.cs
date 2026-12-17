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

    public IReadOnlyList<ModerationHistoryItem> History { get; private set; } = [];
    public int CurrentPage { get; private set; } = 1;
    public bool HasMore { get; private set; }

    public async Task<IActionResult> OnGetAsync(int pageNumber = 1, CancellationToken ct = default)
    {
        ModerationHistoryPage? result = await workflow.GetCaseHistoryAsync(Actor, allowSysAdmin: false, pageNumber, ct);
        if (result == null) return StatusCode(StatusCodes.Status403Forbidden);

        History = result.Items;
        CurrentPage = result.Page;
        HasMore = result.HasMore;
        return Page();
    }
}
