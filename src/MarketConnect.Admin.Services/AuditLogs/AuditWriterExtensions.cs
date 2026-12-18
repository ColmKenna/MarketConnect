namespace MarketConnect.Admin.Services.AuditLogs;

internal static class AuditWriterExtensions
{
    public static Task AuditDeniedAsync(
        this IAuditWriter auditWriter,
        AuditCategory category,
        AuditAction action,
        AuditReasonCode reasonCode,
        string? targetId,
        string? targetName,
        string details,
        CancellationToken cancellationToken)
        => auditWriter.WriteAsync(new AdminAuditEvent(
            category, action, AuditOutcome.Denied, reasonCode,
            targetId, targetName, Details: details), cancellationToken);

    public static async Task AuditFailedAsync(
        this IAuditWriter auditWriter,
        AuditCategory category,
        AuditAction action,
        string? targetId,
        string? targetName,
        Exception ex,
        CancellationToken cancellationToken,
        string? failureMarkerKey = null)
    {
        // Precedence: the innermost catch that knows the target's name wins. This marker lets it
        // claim the audit event so the outer ExecuteAuditedAsync wrapper - which may only have the ID -
        // does not overwrite a named entry with an unnamed one. The wrapper remains the fallback
        // for exceptions thrown before the entity is loaded.
        string marker = string.IsNullOrWhiteSpace(failureMarkerKey)
            ? GetDefaultFailureMarkerKey(category)
            : failureMarkerKey;
        if (ex.Data.Contains(marker))
            return;

        ex.Data[marker] = true;
        await auditWriter.WriteAsync(new AdminAuditEvent(
            category, action, AuditOutcome.Failed, AuditReasonCode.PersistenceFailure,
            targetId, targetName, Details: $"Unexpected error ({ex.GetType().Name})"), cancellationToken);
    }

    public static async Task<T> ExecuteAuditedAsync<T>(
        this IAuditWriter auditWriter,
        AuditCategory category,
        AuditAction action,
        string? targetId,
        string? targetName,
        Func<Task<T>> operation,
        CancellationToken cancellationToken,
        string? failureMarkerKey = null)
    {
        try
        {
            return await operation();
        }
        catch (Exception ex)
        {
            await auditWriter.AuditFailedAsync(
                category, action, targetId, targetName, ex, cancellationToken, failureMarkerKey);
            throw;
        }
    }

    internal static string GetDefaultFailureMarkerKey(AuditCategory category)
        => $"MarketConnect.Admin.Audit.{category.Value}.Failed";
}
