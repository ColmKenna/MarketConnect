using MarketConnect.Admin.Services.AuditLogs;

namespace MarketConnect.Admin.Services.Users;

public class UserListService(
    IIdentityUserAdministrationStore store,
    IAuditWriter auditWriter) : IUserListService
{
    private readonly IAuditWriter _auditWriter = auditWriter;
    private readonly IIdentityUserAdministrationStore _store = store;

    public Task<ListResult<UserListItem>> GetUsersAsync(
        ListQuery query,
        CancellationToken cancellationToken = default) =>
        _store.GetUsersAsync(query, cancellationToken);

    public async Task<UserUnlockResult> UnlockUserAsync(
        UserActionContext context,
        CancellationToken cancellationToken = default)
    {
        UserId userId = context.Target;
        try
        {
            (UserUnlockResult result, string targetName) = await _store.UnlockUserAsync(context, cancellationToken);

            switch (result.Status)
            {
                case UserUnlockStatus.NotFound:
                    await _auditWriter.WriteAsync(new AdminAuditEvent(
                        AuditCategory.User, AuditAction.Unlock, AuditOutcome.Denied, AuditReasonCode.NotFound,
                        userId.Value, targetName, Details: "User not found."), cancellationToken);
                    return result;

                case UserUnlockStatus.SelfActionBlocked:
                    await _auditWriter.WriteAsync(new AdminAuditEvent(
                        AuditCategory.User, AuditAction.Unlock, AuditOutcome.Denied, AuditReasonCode.SelfAction,
                        userId.Value, targetName, Details: "Cannot unlock your own account."), cancellationToken);
                    return result;

                case UserUnlockStatus.Failed:
                    await _auditWriter.WriteAsync(new AdminAuditEvent(
                        AuditCategory.User, AuditAction.Unlock, AuditOutcome.Denied, AuditReasonCode.ValidationFailed,
                        userId.Value, targetName,
                        Details: string.Join(" ", result.Errors)), cancellationToken);
                    return result;
            }

            await _auditWriter.WriteAsync(new AdminAuditEvent(
                AuditCategory.User, AuditAction.Unlock, AuditOutcome.Succeeded, AuditReasonCode.Succeeded,
                userId.Value, targetName,
                Details: $"Unlocked user '{targetName}'"), cancellationToken);

            return result;
        }
        catch (Exception ex)
        {
            await _auditWriter.WriteAsync(new AdminAuditEvent(
                AuditCategory.User, AuditAction.Unlock, AuditOutcome.Failed, AuditReasonCode.PersistenceFailure,
                userId.Value, userId.Value,
                Details: $"Unexpected error ({ex.GetType().Name})"), cancellationToken);
            throw;
        }
    }
}