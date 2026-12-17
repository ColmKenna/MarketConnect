using MarketConnect.Admin.Data;
using MarketConnect.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.Admin.Pages.Moderation;

[Authorize, RequiresSharingSchema, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class IndexModel(UserManager<ApplicationUser> users, ModerationWorkflow workflow, IConfiguration config) : PageModel
{
    private string Actor => users.GetUserId(User) ?? throw new UnauthorizedAccessException();
    private string Issuer => config["Registration:Authority"]?.TrimEnd('/') ?? "";

    public DateTimeOffset Now => workflow.Now;
    public string CurrentStaffId => users.GetUserId(User) ?? "";
    public List<ModerationQueueItem> Queue { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        List<ModerationQueueItem>? queue = await workflow.GetQueueAsync(Actor, Issuer, ct);
        if (queue == null) return StatusCode(StatusCodes.Status403Forbidden);

        Queue = queue;
        return Page();
    }
}
