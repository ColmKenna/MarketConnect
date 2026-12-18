using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MarketConnect.Admin.Data.Adapters;

/// <summary>
///     Shared retry and transaction runner for EF Core admin stores backed by
///     <see cref="ApplicationDbContext" />. Clears the change tracker at the start of every
///     execution-strategy attempt and returns the operation result directly so retries never
///     reuse stale tracked entities or closure state.
/// </summary>
internal static class AdminStoreTransactionRunner
{
    public static Task<TResult> ExecuteAsync<TResult>(
        ApplicationDbContext dbContext,
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default) =>
        dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            dbContext.ChangeTracker.Clear();
            return await operation(token);
        }, cancellationToken);

    public static Task<TResult> ExecuteInTransactionAsync<TResult>(
        ApplicationDbContext dbContext,
        Func<IDbContextTransaction, CancellationToken, Task<TResult>> operation,
        IsolationLevel? isolationLevel = null,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            dbContext,
            token => WithTransactionAsync(dbContext, operation, isolationLevel, token),
            cancellationToken);

    public static async Task<TResult> WithTransactionAsync<TResult>(
        ApplicationDbContext dbContext,
        Func<IDbContextTransaction, CancellationToken, Task<TResult>> operation,
        IsolationLevel? isolationLevel = null,
        CancellationToken cancellationToken = default)
    {
        await using IDbContextTransaction transaction = isolationLevel.HasValue
            ? await dbContext.Database.BeginTransactionAsync(isolationLevel.Value, cancellationToken)
            : await dbContext.Database.BeginTransactionAsync(cancellationToken);

        return await operation(transaction, cancellationToken);
    }
}
