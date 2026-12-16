using MarketConnect.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages.Exchanges;

public sealed class DetailsModel(SharingProfiles profiles, ExchangeWorkflow exchanges) : PageModel
{
    public ExchangeSummary Exchange { get; private set; } = null!;
    public Guid MemberId { get; private set; }
    public bool IsSharer => Exchange.SharerId == MemberId;

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } member) return Forbid();
        // Anyone other than the two parties sees the same 404 as an exchange that doesn't exist.
        if (await exchanges.LoadForPartyAsync(member.Id, id, ct) is not { } exchange) return NotFound();
        Exchange = exchange;
        MemberId = member.Id;
        return Page();
    }
}
