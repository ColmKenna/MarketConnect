using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Pages;

public sealed class ActivityModel(SharingProfiles profiles, VerificationWorkflow workflow, RequestWorkflow requests,
    ExchangeWorkflow exchanges, IDataProtectionProvider keys) : PageModel
{
    private readonly IDataProtector receipts = keys.CreateProtector("Activity.Display.v1");
    public List<ActivityEntry> Entries { get; private set; } = [];
    public string Receipt { get; private set; } = "";
    public bool More { get; private set; }
    public List<RequestSummary> Expiring { get; private set; } = [];
    public List<OverdueLoan> Overdue { get; private set; } = [];
    public DateTimeOffset Now { get; } = requests.Now;

    public async Task<IActionResult> OnGetAsync(long? before, CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } p) return Forbid();
        Overdue = await exchanges.OverdueForMemberAsync(p.Id, ct);
        Expiring = await requests.ExpiringForSeekerAsync(p.Id, ct);
        Entries = await workflow.Feed(p.Id).Where(x => before == null || x.Id < before).Take(21).ToListAsync(ct);
        More = Entries.Count > 20;
        if (More) Entries.RemoveAt(20);
        Receipt = receipts.CreateProtector(p.Id.ToString()).Protect(string.Join(",", Entries.Where(x => !x.Seen).Select(x => x.Id)));
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string receipt, CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } p || string.IsNullOrEmpty(receipt)) return BadRequest();
        try
        {
            var ids = receipts.CreateProtector(p.Id.ToString()).Unprotect(receipt)
                .Split(',', StringSplitOptions.RemoveEmptyEntries).Select(long.Parse).ToArray();
            if (ids.Length > 0) await workflow.Feed(p.Id).Where(x => ids.Contains(x.Id) && !x.Seen)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.Seen, true), ct);
            return new JsonResult(await workflow.Feed(p.Id).CountAsync(x => !x.Seen, ct));
        }
        catch (System.Security.Cryptography.CryptographicException) { return BadRequest(); }
    }
}
