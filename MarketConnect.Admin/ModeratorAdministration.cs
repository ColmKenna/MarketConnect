using System.Security.Claims;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Services.AuditLogs;
using MarketConnect.Data;
using Microsoft.AspNetCore.Identity;

namespace MarketConnect.Admin;

public sealed class ModeratorAdministration(UserManager<ApplicationUser> users, ModerationWorkflow workflow, IAuditWriter audit)
{
    public async Task<bool> ChangeAsync(ClaimsPrincipal principal, string? staff, bool? grant)
    {
        AuditOutcome outcome = AuditOutcome.Failed;
        string? targetId = null;
        try
        {
            if (principal.IsInRole(Config.SysAdminRole) && users.GetUserId(principal) is { } actor &&
                !string.IsNullOrWhiteSpace(staff) && grant.HasValue &&
                await users.FindByNameAsync(staff.Trim()) is { RegistrationConsentUtc: null } target)
            {
                targetId = target.Id;
                if (await workflow.PermissionAsync(actor, target.Id, grant.Value))
                {
                    outcome = AuditOutcome.Succeeded;
                    return true;
                }
            }

            outcome = AuditOutcome.Denied;
            return false;
        }
        finally
        {
            await audit.WriteAsync(new AdminAuditEvent(
                AuditCategory.User,
                AuditAction.Update,
                outcome,
                outcome == AuditOutcome.Succeeded ? AuditReasonCode.Succeeded :
                    outcome == AuditOutcome.Denied ? AuditReasonCode.ValidationFailed :
                    new AuditReasonCode("ModeratorPermissionFailed"),
                TargetId: targetId,
                Details: grant == true ? "Grant Moderator" : "Revoke Moderator"));
        }
    }
}
