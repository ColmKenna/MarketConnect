using MarketConnect.Admin.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.Admin.Pages.Admin;

[Authorize(Policy = "SysAdminOnly"), RequiresSharingSchema]
public sealed class ModeratorsModel(ModeratorAdministration administration) : PageModel
{
    [TempData] public string? Status { get; set; }

    public async Task<IActionResult> OnPostAsync(string staff, bool? grant)
    {
        if (!await administration.ChangeAsync(User, staff, grant))
            Status = "No change made. Choose another staff account, or check whether it already has this access.";
        else Status = grant == true ? "Moderator access granted." : "Moderator access revoked.";
        return RedirectToPage();
    }
}
