using MarketConnect.Admin.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Admin.Pages.Admin.Suspensions;

[RequiresSharingSchema, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class IndexModel(SuspensionAdministration admin) : PageModel
{
    public sealed record Row(Guid Id, string Name, bool Suspended, Guid? CaseId, string? Note);
    public List<Row> Queue { get; private set; } = [];
    public List<Row> Results { get; private set; } = [];
    public string? Search { get; private set; }

    public async Task OnGetAsync(string? search, CancellationToken ct)
    {
        var members = admin.Members(User);
        Queue = await (from item in admin.Escalations(User)
                       join m in members on item.SubjectOwnerId equals m.Id
                       orderby item.UpdatedAt
                       select new Row(m.Id, m.ProfileName, m.Suspended, item.Id, item.EscalationNote)).ToListAsync(ct);
        Search = search?.Trim();
        if (string.IsNullOrEmpty(Search)) return;
        var matches = Guid.TryParse(Search, out var id)
            ? members.Where(m => m.Id == id)
            : members.Where(m => m.ProfileName.Contains(Search));
        Results = await matches.OrderBy(m => m.ProfileName).ThenBy(m => m.Id).Take(26)
            .Select(m => new Row(m.Id, m.ProfileName, m.Suspended, null, null)).ToListAsync(ct);
    }
}
