using MarketConnect.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages.Exchanges;

public sealed class IndexModel(SharingProfiles profiles, ExchangeWorkflow exchanges) : PageModel
{
    public List<ExchangeSummary> Exchanges { get; private set; } = [];
    public Guid MemberId { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } member) return Forbid();
        MemberId = member.Id;
        Exchanges = await exchanges.ListForMemberAsync(member.Id, ct);
        return Page();
    }
}
