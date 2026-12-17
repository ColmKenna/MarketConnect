using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages.Exchanges;

public sealed class IndexModel(SharingProfiles profiles, ExchangeWorkflow exchanges) : PageModel
{
    public List<ExchangeSummary> Exchanges { get; private set; } = [];
    // Loans the Member holds and has lent, overdue first, then soonest due.
    public List<ExchangeSummary> Borrowed { get; private set; } = [];
    public List<ExchangeSummary> LentOut { get; private set; } = [];
    public Guid MemberId { get; private set; }
    public DateOnly Today => exchanges.Today;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (await profiles.EnsureAsync(User, ct) is not { } member) return Forbid();
        MemberId = member.Id;
        Exchanges = await exchanges.ListForMemberAsync(member.Id, ct);
        var loans = Exchanges.Where(e => e.State == ExchangeState.OnLoan)
            .OrderBy(e => Overdue(e) ? 0 : 1).ThenBy(e => e.DueOn).ThenBy(e => e.Id).ToList();
        Borrowed = loans.Where(e => e.SeekerId == member.Id).ToList();
        LentOut = loans.Where(e => e.SharerId == member.Id).ToList();
        return Page();
    }

    public bool Overdue(ExchangeSummary loan) => ExchangeRules.Overdue(loan.State, loan.DueOn, Today);
}
