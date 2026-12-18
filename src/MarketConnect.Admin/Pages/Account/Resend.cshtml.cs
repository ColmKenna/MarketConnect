using System.ComponentModel.DataAnnotations;
using MarketConnect.Admin.Registration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.Admin.Pages.Account;

[AllowAnonymous]
public sealed class ResendModel(MemberAccess access) : PageModel
{
    [BindProperty, Required, EmailAddress] public string Email { get; set; } = "";
    [BindProperty, Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    public bool Sent { get; private set; }

    public async Task OnPostAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return;

        Sent = await access.CheckAsync(Email, Password, true, ct) == PasswordResult.Sent;
        if (!Sent)
            ModelState.AddModelError("", "Invalid email or password.");
    }
}
