using MarketConnect.Admin.Data;
using MarketConnect.Admin.Pages.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.Admin.Pages.Admin;

[Authorize(Policy = "SysAdminOnly"), RequiresSharingSchema]
public sealed class ReviewersModel(ReviewerAdministration administration) : PageModel
{
    public async Task<IActionResult> OnPostAsync(string staff, bool? grant)
    {
        if (!await administration.ChangeAsync(User, staff, grant))
            TempData.SetErrorMessage("Choose another staff account.");
        else
            TempData.SetStatusMessage(grant == true ? "Reviewer access granted." : "Reviewer access revoked.");
        return RedirectToPage();
    }
}
