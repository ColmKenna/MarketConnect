using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.Admin.Pages.Account;

[AllowAnonymous]
public sealed class RegisterModel : PageModel
{
    [BindProperty]
    public RegistrationInput Input { get; set; } = new();

    public bool PreviewValidated { get; private set; }

    public IActionResult OnPost()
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

        PreviewValidated = ModelState.IsValid;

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
        public string ProfileName { get; set; } = string.Empty;

        public bool ProfileNameEdited { get; set; }

        [Display(Name = "Email address")]
        [Required(ErrorMessage = "Enter your email address.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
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
