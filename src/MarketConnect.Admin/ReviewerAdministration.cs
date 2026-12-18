using System.Security.Claims;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Services.AuditLogs;
using MarketConnect.Data;
using Microsoft.AspNetCore.Identity;

namespace MarketConnect.Admin;

public sealed class ReviewerAdministration(UserManager<ApplicationUser> users, VerificationWorkflow workflow, IAuditWriter audit)
{
    public Task<bool> ChangeAsync(ClaimsPrincipal principal, string? staff, bool? grant) =>
        StaffPermissionAdministration.ChangeAsync(
            users,
            audit,
            principal,
            staff,
            grant,
            workflow.Permission,
            "ReviewPermissionFailed",
            "Verification Reviewer");
}
