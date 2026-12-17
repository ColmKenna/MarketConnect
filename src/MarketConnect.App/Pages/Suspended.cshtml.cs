using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MarketConnect.App.Pages;

public sealed class SuspendedModel(SharingProfiles profiles, IOptions<ModerationOptions> options,
    ExchangeWorkflow exchanges) : PageModel
{
    // The Member's items tracked to their return, which they can still reach through wind-down access.
    public IReadOnlyList<ExchangeSummary> Loans { get; private set; } = [];
    public Guid MemberId { get; private set; }
    public string Name { get; private set; } = "";
    public string? Reason { get; private set; }
    public DateTimeOffset? Since { get; private set; }
    public string Support => options.Value.SupportContactUrl;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { Suspended: true } member)
            return RedirectToPage("/Index");

        Name = member.ProfileName;
        Reason = member.SuspensionReason;
        Since = member.SuspendedAt;
        MemberId = member.Id;
        Loans = await exchanges.WindDownFor(member.Id).OrderBy(e => e.DueOn).ThenBy(e => e.ListingTitle).ToListAsync(ct);
        return Page();
    }
}
