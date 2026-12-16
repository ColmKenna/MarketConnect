using MarketConnect.Admin.Data;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Admin.Pages.Admin.Suspensions;

[RequiresSharingSchema, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class HistoryModel(SuspensionAdministration admin, MarketConnectDbContext db) : PageModel
{
    public sealed record Row(string Name, MemberSuspension Entry);
    public List<Row> Rows { get; private set; } = [];

    public async Task OnGetAsync(Guid? id, CancellationToken ct)
    {
        Rows = await (from s in db.MemberSuspensions.AsNoTracking()
                      join m in admin.Members(User) on s.MemberProfileId equals m.Id
                      where id == null || m.Id == id
                      orderby s.SuspendedAt descending
                      select new Row(m.ProfileName, s)).ToListAsync(ct);
    }
}
