using Microsoft.AspNetCore.Identity;

namespace MarketConnect.Admin.Data;

public class ApplicationUser : IdentityUser
{
    public string? FullName { get; set; }
    public string? ProfileNameSeed { get; set; }
    public string? RegistrationNoticeVersion { get; set; }
    public DateTimeOffset? RegistrationConsentUtc { get; set; }
    public Guid? ConfirmationGeneration { get; set; }
    public Guid? SessionVersion { get; set; }
}
