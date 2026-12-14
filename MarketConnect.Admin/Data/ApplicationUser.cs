using Microsoft.AspNetCore.Identity;

namespace MarketConnect.Admin.Data;

public class ApplicationUser : IdentityUser
{
    public string? FullName { get; set; }
}