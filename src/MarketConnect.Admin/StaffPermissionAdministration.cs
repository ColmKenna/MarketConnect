using System.Security.Claims;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Services.AuditLogs;
using Microsoft.AspNetCore.Identity;

namespace MarketConnect.Admin;

internal static class StaffPermissionAdministration
{
    internal static async Task<bool> ChangeAsync(
        UserManager<ApplicationUser> users,
        IAuditWriter audit,
        ClaimsPrincipal principal,
        string? staff,
        bool? grant,
        Func<string, string, bool, Task<bool>> changePermissionAsync,
        string failureReasonCode,
        string auditLabel)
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
                if (await changePermissionAsync(actor, target.Id, grant.Value))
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
                    new AuditReasonCode(failureReasonCode),
                TargetId: targetId,
                Details: grant == true ? $"Grant {auditLabel}" : $"Revoke {auditLabel}"));
        }
    }
}
