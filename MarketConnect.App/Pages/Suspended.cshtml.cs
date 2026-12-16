using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace MarketConnect.App.Pages;

public sealed class SuspendedModel(SharingProfiles profiles, IOptions<ModerationOptions> options) : PageModel
{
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
        return Page();
    }
}
