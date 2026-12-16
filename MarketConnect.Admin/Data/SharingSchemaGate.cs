using MarketConnect.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Admin.Data;

/// <summary>
///     The App applies MarketConnectDb migrations and starts after Admin, so Admin cannot gate its own
///     startup on that schema. Pages that use it check per request until the schema is first confirmed
///     current, and fail closed with 503 rather than a 500 from a missing table.
/// </summary>
public sealed class SharingSchemaGate(ILogger<SharingSchemaGate> logger)
{
    private volatile bool _ready;

    public async Task<bool> IsReadyAsync(MarketConnectDbContext db, CancellationToken ct)
    {
        if (_ready) return true;
        try
        {
            var pending = (await db.Database.GetPendingMigrationsAsync(ct)).ToArray();
            _ready = pending.Length == 0;
            if (!_ready)
                logger.LogWarning("MarketConnectDb has {PendingMigrationCount} pending migration(s); member verification pages are unavailable.",
                    pending.Length);
        }
        catch (SqlException ex)
        {
            logger.LogWarning(ex, "Unable to verify the MarketConnectDb migration state.");
        }
        return _ready;
    }
}

[AttributeUsage(AttributeTargets.Class)]
public sealed class RequiresSharingSchemaAttribute : Attribute, IAsyncPageFilter
{
    public Task OnPageHandlerSelectionAsync(PageHandlerSelectedContext context) => Task.CompletedTask;

    public async Task OnPageHandlerExecutionAsync(PageHandlerExecutingContext context, PageHandlerExecutionDelegate next)
    {
        var services = context.HttpContext.RequestServices;
        if (await services.GetRequiredService<SharingSchemaGate>()
                .IsReadyAsync(services.GetRequiredService<MarketConnectDbContext>(), context.HttpContext.RequestAborted))
        {
            await next();
            return;
        }

        context.Result = new ContentResult
        {
            StatusCode = StatusCodes.Status503ServiceUnavailable, ContentType = "text/plain",
            Content = "Member verification is not ready yet. Try again shortly."
        };
    }
}
