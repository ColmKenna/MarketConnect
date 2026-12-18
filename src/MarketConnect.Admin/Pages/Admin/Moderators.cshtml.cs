using MarketConnect.Admin.Data;
using MarketConnect.Admin.Pages.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.Admin.Pages.Admin;

[Authorize(Policy = "SysAdminOnly"), RequiresSharingSchema]
public sealed class ModeratorsModel(ModeratorAdministration administration) : PageModel
{
    public async Task<IActionResult> OnPostAsync(string staff, bool? grant)
    {
        if (!await administration.ChangeAsync(User, staff, grant))
            TempData.SetErrorMessage("No change made. Choose another staff account, or check whether it already has this access.");
        else
            TempData.SetStatusMessage(grant == true ? "Moderator access granted." : "Moderator access revoked.");
        return RedirectToPage();
    }
}
