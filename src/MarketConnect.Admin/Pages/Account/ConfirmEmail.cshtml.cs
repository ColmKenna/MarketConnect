using MarketConnect.Admin.Registration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.Admin.Pages.Account;

[AllowAnonymous, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ConfirmEmailModel(MemberAccess access, IConfiguration configuration) : PageModel
{
    public ConfirmationResult Result { get; private set; }
    public string SignInUrl => $"{(configuration["Clients:MemberUri"] ?? "https://localhost:5010").TrimEnd('/')}/";

    public async Task OnGetAsync(string? code, CancellationToken ct)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Result = await access.ConfirmAsync(code, ct);
    }
}
