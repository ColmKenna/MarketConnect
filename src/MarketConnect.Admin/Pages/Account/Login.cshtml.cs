using System.ComponentModel.DataAnnotations;
using Duende.IdentityServer.Events;
using Duende.IdentityServer.Services;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Registration;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace MarketConnect.Admin.Pages.Account;

// Reachable before sign-in by definition; exempt from the fallback policy.
[AllowAnonymous]
public class LoginModel(
    SignInManager<ApplicationUser> signInManager,
    IIdentityServerInteractionService interaction,
    IEventService events) : PageModel
{
    private readonly IEventService _events = events;
    private readonly IIdentityServerInteractionService _interaction = interaction;
    private readonly SignInManager<ApplicationUser> _signInManager = signInManager;

    [BindProperty] public InputModel Input { get; set; } = new();

    public string? ReturnUrl { get; set; }
    public string? ErrorMessage { get; set; }

    public async Task<IActionResult> OnGetAsync(string? returnUrl)
    {
        ReturnUrl = returnUrl;
        if (returnUrl != null && (await _interaction.GetAuthorizationContextAsync(returnUrl,
                HttpContext.RequestAborted))?.Client.ClientId == MemberClient.Id)
            return RedirectToPage("MemberLogin", new { returnUrl });
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl)
    {
        ReturnUrl = returnUrl;

        if (!ModelState.IsValid) return Page();

        var candidate = await _signInManager.UserManager.FindByNameAsync(Input.Username);
        SignInResult result = candidate is { RegistrationConsentUtc: null }
            ? await _signInManager.PasswordSignInAsync(candidate, Input.Password, false, true)
            : SignInResult.Failed;

        if (result.Succeeded)
        {
            ApplicationUser? user = await _signInManager.UserManager.FindByNameAsync(Input.Username);
            await _events.RaiseAsync(new UserLoginSuccessEvent(Input.Username, user!.Id, Input.Username),
                HttpContext.RequestAborted);

            if (returnUrl is not null && (_interaction.IsValidReturnUrl(returnUrl) || Url.IsLocalUrl(returnUrl)))
            {
                return Redirect(returnUrl);
            }

            return Redirect("~/");
        }

        await _events.RaiseAsync(new UserLoginFailureEvent(Input.Username, "invalid credentials"),
            HttpContext.RequestAborted);
        ErrorMessage = "Invalid username or password.";
        return Page();
    }

    public class InputModel
    {
        [Required] public string Username { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }
}
