using MarketConnect.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages.Requests;

public sealed class DetailsModel(SharingProfiles profiles, RequestWorkflow requests) : PageModel
{
    public RequestSummary Summary { get; private set; } = null!;
    public bool IsSharer { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } member) return Forbid();
        // Anyone other than the Seeker and the Sharer sees the same 404 as a request that doesn't exist.
        if (await requests.LoadForPartyAsync(member.Id, id, ct) is not { } request) return NotFound();
        Summary = request;
        IsSharer = request.SharerId == member.Id;
        return Page();
    }
}
