using MarketConnect.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages.Requests;

public sealed class IndexModel(SharingProfiles profiles, RequestWorkflow requests) : PageModel
{
    public RequestLists Lists { get; private set; } = new([], []);
    public DateTimeOffset Now { get; } = requests.Now;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } member) return Forbid();
        Lists = await requests.ListForMemberAsync(member.Id, ct);
        return Page();
    }
}
