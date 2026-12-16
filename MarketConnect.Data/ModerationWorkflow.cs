using System.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

public sealed class ModerationWorkflow(MarketConnectDbContext db, TimeProvider time)
{
    public DateTimeOffset Now => time.GetUtcNow();

    private Task<T> Atomic<T>(Func<Task<T>> work) => db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
    {
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var result = await work();
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return result;
    });

    private void Audit(string actor, string action, Guid? caseId = null, Guid? targetProfileId = null, string? detail = null) =>
        db.Add(new ModerationAudit
        {
            At = Now,
            Actor = actor,
            Action = action,
            CaseId = caseId,
            TargetProfileId = targetProfileId,
            Detail = detail
        });

    public Task<bool> IsModeratorAsync(string actor) =>
        string.IsNullOrWhiteSpace(actor)
            ? Task.FromResult(false)
            : db.ModeratorGrants.FromSql($"SELECT * FROM ModeratorGrants WITH (HOLDLOCK) WHERE StaffId = {actor}").AnyAsync();

    public Task<bool> PermissionAsync(string admin, string target, bool grant) => Atomic(async () =>
    {
        if (string.IsNullOrWhiteSpace(admin) || string.IsNullOrWhiteSpace(target)) return false;

        string trimmedAdmin = admin.Trim();
        string trimmedTarget = target.Trim();
        if (trimmedAdmin == trimmedTarget)
        {
            Audit(trimmedAdmin, "Denied self assignment", detail: trimmedTarget);
            return false;
        }

        ModeratorGrant? existing = await db.ModeratorGrants.FindAsync(trimmedTarget);
        if (grant && existing == null)
            db.ModeratorGrants.Add(new ModeratorGrant { StaffId = trimmedTarget });
        else if (!grant && existing != null)
        {
            db.ModeratorGrants.Remove(existing);
            await db.ModerationCases.Where(x => x.ClaimedBy == trimmedTarget).ExecuteUpdateAsync(set => set
                .SetProperty(x => x.ClaimToken, (Guid?)null)
                .SetProperty(x => x.ClaimUntil, (DateTimeOffset?)null)
                .SetProperty(x => x.ClaimedBy, (string?)null));
        }

        Audit(trimmedAdmin, grant ? "Grant Moderator" : "Revoke Moderator", detail: trimmedTarget);
        return true;
    });
}
