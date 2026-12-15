using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Duende.IdentityServer.Services;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Registration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.Admin.Pages.Account;

[AllowAnonymous]
public sealed class MemberLoginModel(IIdentityServerInteractionService interaction, MemberAccess access,
    SignInManager<ApplicationUser> signIn, IConfiguration configuration, TimeProvider clock) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }
    [BindProperty, Required, EmailAddress] public string Email { get; set; } = "";
    [BindProperty, Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    public bool NeedsConfirmation { get; private set; }
    [BindProperty] public bool RememberMe { get; set; }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid) return Page();
        if (ReturnUrl == null || !Url.IsLocalUrl(ReturnUrl)
            || (await interaction.GetAuthorizationContextAsync(ReturnUrl, ct))?.Client.ClientId != MemberClient.Id)
            return Redirect(configuration["Clients:MemberUri"] ?? "https://localhost:5010");

        var result = await access.CheckAsync(Email, Password, false, ct);
        if (result == PasswordResult.Accepted)
        {
            var user = await signIn.UserManager.FindByEmailAsync(Email.Trim());
            if (user is { EmailConfirmed: true, RegistrationConsentUtc: not null, SessionVersion: { } sessionVersion }
                && await signIn.CanSignInAsync(user))
            {
                var properties = new AuthenticationProperties
                {
                    IsPersistent = RememberMe,
                    AllowRefresh = false,
                    ExpiresUtc = clock.GetUtcNow().AddDays(30)
                };
                await signIn.SignInWithClaimsAsync(user, properties,
                [
                    new Claim("member_remember", RememberMe ? "yes" : "no"),
                    new Claim(MemberClient.SessionVersionClaim, sessionVersion.ToString("N"))
                ]);
                return LocalRedirect(ReturnUrl);
            }
        }

        NeedsConfirmation = result == PasswordResult.NeedsConfirmation;
        if (!NeedsConfirmation) ModelState.AddModelError("", "Invalid email or password.");
        return Page();
    }
}
