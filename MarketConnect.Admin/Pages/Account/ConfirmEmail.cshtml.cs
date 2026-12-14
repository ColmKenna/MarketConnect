using MarketConnect.Admin.Registration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.Admin.Pages.Account;

[AllowAnonymous, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ConfirmEmailModel(MemberAccess access) : PageModel
{
    public ConfirmationResult Result { get; private set; }

    public async Task OnGetAsync(string? code, CancellationToken ct)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Result = await access.ConfirmAsync(code, ct);
    }
}
