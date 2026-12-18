using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using MarketConnect.Admin.Registration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.Admin.Pages.Account;

[AllowAnonymous]
public sealed class RegisterModel(
    RegistrationService registration,
    IConfiguration configuration,
    IWebHostEnvironment environment) : PageModel
{
    [BindProperty]
    public RegistrationInput Input { get; set; } = new();

    public bool PreviewValidated { get; private set; }
    public bool RegistrationAccepted { get; private set; }
    public bool RegistrationUnavailable { get; private set; }
    public bool RegistrationEnabled =>
        (environment.IsDevelopment() || environment.IsEnvironment("Testing"))
        && configuration.GetValue<bool>("Registration:Enabled");
    public string CancelUrl => $"{(configuration["Clients:MemberUri"] ?? "https://localhost:5010").TrimEnd('/')}/Join?handler=Cancel";

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(Input.Password))
        {
            if (Input.Password.Length < 8)
                ModelState.AddModelError("Input.Password", "Use at least 8 characters.");
            if (!Input.Password.Any(char.IsAsciiDigit))
                ModelState.AddModelError("Input.Password", "Include at least one number.");
            if (!Input.Password.Any(character => !char.IsLetterOrDigit(character) && !char.IsWhiteSpace(character)))
                ModelState.AddModelError("Input.Password", "Include at least one special character.");
        }

        if (!Input.PrivacyConsent)
            ModelState.AddModelError("Input.PrivacyConsent", "Agree to the privacy notice to continue.");
        if (!Input.IsAdult)
            ModelState.AddModelError("Input.IsAdult", "Confirm that you are 18 or older.");
        if (!string.IsNullOrWhiteSpace(Input.Email)
            && (!MailAddress.TryCreate(Input.Email.Trim(), out MailAddress? address)
                || !string.Equals(address.Address, Input.Email.Trim(), StringComparison.Ordinal)))
            ModelState.AddModelError("Input.Email", "Enter a valid email address.");

        if (ModelState.IsValid)
        {
            if (RegistrationEnabled)
            {
                RegistrationAccepted = await registration.RegisterAsync(
                    Input.FullName, Input.ProfileName, Input.Email, Input.Password, cancellationToken);
                RegistrationUnavailable = !RegistrationAccepted;
                if (RegistrationUnavailable)
                    Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            }
            else
            {
                PreviewValidated = true;
            }
        }

        Input.Password = string.Empty;
        Input.ConfirmPassword = string.Empty;
        ModelState.SetModelValue("Input.Password", null, null);
        ModelState.SetModelValue("Input.ConfirmPassword", null, null);
        return Page();
    }

    public sealed class RegistrationInput
    {
        [Display(Name = "Full name")]
        [Required(ErrorMessage = "Enter your full name.")]
        public string FullName { get; set; } = string.Empty;

        [Display(Name = "Profile name")]
        [Required(ErrorMessage = "Enter a profile name.")]
        [StringLength(100, ErrorMessage = "Use 100 characters or fewer for your profile name.")]
        public string ProfileName { get; set; } = string.Empty;

        public bool ProfileNameEdited { get; set; }

        [Display(Name = "Email address")]
        [Required(ErrorMessage = "Enter your email address.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        [StringLength(256, ErrorMessage = "Use 256 characters or fewer for your email address.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Enter a password.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Confirm password")]
        [Required(ErrorMessage = "Enter your password again.")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;

        public bool PrivacyConsent { get; set; }
        public bool IsAdult { get; set; }
    }
}
