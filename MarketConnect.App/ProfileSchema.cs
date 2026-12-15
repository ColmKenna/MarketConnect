using MarketConnect.Data;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App;

public static class ProfileSchema
{
    public static async Task EnsureReadyAsync(MarketConnectDbContext db, bool isDevelopment, CancellationToken ct)
    {
        if (isDevelopment) await db.Database.MigrateAsync(ct);

        var pending = await db.Database.GetPendingMigrationsAsync(ct);
        if (pending.Any())
            throw new InvalidOperationException(
                $"Apply the sharing migration bundle to MarketConnectDb before startup. Pending migrations: {string.Join(", ", pending)}");
    }
}
