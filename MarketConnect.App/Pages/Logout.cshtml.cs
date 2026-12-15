using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App.Pages;

[SkipMemberSessionFreshness]
public sealed class LogoutModel : PageModel
{
    public IActionResult OnGet() => RedirectToPage("/Index");

    public async Task<IActionResult> OnPostAsync()
    {
        var hint = await HttpContext.GetTokenAsync("id_token");
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        try
        {
            var properties = new AuthenticationProperties { RedirectUri = "/" };
            properties.Items["member_logout_hint"] = hint;
            await HttpContext.SignOutAsync(OpenIdConnectDefaults.AuthenticationScheme, properties);
            return new EmptyResult();
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or TaskCanceledException)
        {
            return Redirect("/signin-unavailable");
        }
    }
}
