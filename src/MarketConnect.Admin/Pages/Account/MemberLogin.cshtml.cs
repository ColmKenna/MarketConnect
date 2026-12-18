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
    SignInManager<ApplicationUser> signIn, IConfiguration configuration, IWebHostEnvironment environment,
    TimeProvider clock) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }
    [BindProperty, Required, EmailAddress] public string Email { get; set; } = "";
    [BindProperty, Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    public bool NeedsConfirmation { get; private set; }
    [BindProperty] public bool RememberMe { get; set; }
    public string CancelUrl => $"{(configuration["Clients:MemberUri"] ?? "https://localhost:5010").TrimEnd('/')}/Join?handler=Cancel";
    public bool RegistrationEnabled =>
        (environment.IsDevelopment() || environment.IsEnvironment("Testing"))
        && configuration.GetValue<bool>("Registration:Enabled");

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid) return Page();
        if (!await IsMemberReturnUrlAsync(ReturnUrl, ct))
            return Redirect(configuration["Clients:MemberUri"] ?? "https://localhost:5010");

        PasswordCheck check = await access.CheckSignInAsync(Email, Password, ct);
        if (check is { Result: PasswordResult.Accepted, SessionVersion: { } sessionVersion })
        {
            // Bind the session to the version proven with the password. If the account was rotated (for
            // example by a password reset) after the check, the reloaded row no longer matches and the
            // sign-in is refused rather than handed the newer version and security stamp.
            var user = await signIn.UserManager.FindByEmailAsync(Email.Trim());
            if (user is { EmailConfirmed: true, RegistrationConsentUtc: not null }
                && user.Id == check.SubjectId
                && user.SessionVersion == sessionVersion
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
                return LocalRedirect(ReturnUrl!);
            }
        }

        NeedsConfirmation = check.Result == PasswordResult.NeedsConfirmation;
        if (!NeedsConfirmation) ModelState.AddModelError("", "Invalid email or password.");
        return Page();
    }

    private async Task<bool> IsMemberReturnUrlAsync(string? url, CancellationToken ct)
    {
        return url != null && Url.IsLocalUrl(url)
            && (await interaction.GetAuthorizationContextAsync(url, ct))?.Client.ClientId == MemberClient.Id;
    }
}
