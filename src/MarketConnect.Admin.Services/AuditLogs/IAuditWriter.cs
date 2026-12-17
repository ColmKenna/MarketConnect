namespace MarketConnect.Admin.Services.AuditLogs;

public interface IAuditWriter
{
    Task WriteAsync(AdminAuditEvent auditEvent, CancellationToken cancellationToken = default);
}