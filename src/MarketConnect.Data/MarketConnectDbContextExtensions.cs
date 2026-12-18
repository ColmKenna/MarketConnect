using System.Data;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

internal static class MarketConnectDbContextExtensions
{
    public static Task<T> AtomicAsync<T>(
        this MarketConnectDbContext db,
        Func<Task<T>> work,
        CancellationToken ct = default) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            var result = await work();
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return result;
        });
}
