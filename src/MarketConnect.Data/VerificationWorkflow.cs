using System.Data;
using System.Diagnostics.CodeAnalysis;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

public sealed class VerificationWorkflow(MarketConnectDbContext db, TimeProvider time)
{
    public static readonly string[] Reasons = ["Document unreadable or incomplete", "Document expired",
        "Proof of address too old", "Name does not match the account", "Address does not match the declared locality",
        "Unsupported document type", "Other"];

    public DateTimeOffset Now => time.GetUtcNow();
    public IQueryable<VerificationCase> Cases => db.Set<VerificationCase>();
    public IQueryable<ActivityEntry> Feed(Guid owner) =>
        db.Set<ActivityEntry>().Where(x => x.OwnerId == owner).OrderByDescending(x => x.Id);

    // All changes to a Member's cases lock the profile first, including across hosts.
    private Task<T> AtomicAsync<T>(Func<Task<T>> work) => db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
    {
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var result = await work();
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return result;
    });

    private Task<SharingProfile> Lock(Guid owner) => db.Profiles
        .FromSql($"SELECT * FROM Profiles WITH (UPDLOCK) WHERE Id = {owner}").SingleAsync();

    private void Audit(string actor, string action, VerificationCase? item = null) =>
        db.Add(new ReviewAudit { Actor = actor, Action = action, CaseId = item?.Id, Kind = item?.Kind, At = Now });

    private void Notify(Guid owner, Notice notice, VerificationCase? item = null) =>
        db.Add(new ActivityEntry { OwnerId = owner, Event = notice, CaseId = item?.Id,
            Kind = item?.Kind ?? CheckType.Address, At = Now, Seen = notice is Notice.Submitted or Notice.Withdrawn });

    private Task<long?> LatestNameCorrectionIdAsync(string subject) => db.Set<ReviewAudit>().AsNoTracking()
        .Where(x => x.Actor == subject && x.Action == "Corrected registered name")
        .MaxAsync(x => (long?)x.Id);

    public async Task<string?> Submit(Guid owner, CheckType kind, int? residence, IReadOnlyList<byte[]> pages,
        Func<Task<bool>> current)
    {
        if (!Enum.IsDefined(kind) || pages.Count == 0) return "Refresh and try again.";
        var subject = await db.Profiles.AsNoTracking()
            .Where(x => x.Id == owner).Select(x => x.Subject).SingleAsync();
        var nameCorrectionBefore = await LatestNameCorrectionIdAsync(subject);
        if (!await current()) return "Refresh and try again.";

        return await AtomicAsync<string?>(async () =>
        {
            var p = await Lock(owner);
            if (await LatestNameCorrectionIdAsync(p.Subject) != nameCorrectionBefore)
                return "Refresh and try again.";
            if (kind == CheckType.Address && (residence == null || p.ResidentialLocalityId != residence))
                return "Confirm your current residential locality first.";
            if (kind == CheckType.Identity ? p.IdentityApproved != null : p.AddressApproved != null && !p.PreviousAddress)
                return "Already verified.";
            var history = Cases.Where(x => x.OwnerId == owner && x.Kind == kind);
            if (await history.AnyAsync(x => x.State == Outcome.Pending)) return "Already pending. Check your receipt below.";
            if (kind == CheckType.Address) p.ResidenceLocked = true;
            var item = new VerificationCase { OwnerId = owner, Kind = kind, Received = Now, Repeat = await history.AnyAsync() };
            db.Add(item);
            for (int i = 0; i < pages.Count; i++)
                db.Add(new EvidencePage { CaseId = item.Id, Position = i, Image = pages[i] });
            Notify(owner, Notice.Submitted, item);
            Audit(p.Subject, "Submitted", item);
            return null;
        });
    }

    private async Task Close(VerificationCase item, string actor, Outcome state)
    {
        if (await db.Set<EvidencePage>().Where(x => x.CaseId == item.Id).ExecuteDeleteAsync() == 0)
            throw new InvalidOperationException("Evidence purge could not be confirmed.");
        Release(item);
        item.Closed = Now;
        item.State = state;
        Audit(actor, state.ToString(), item);
        Notify(item.OwnerId, state switch
        {
            Outcome.Approved => Notice.Approved, Outcome.Rejected => Notice.Rejected, _ => Notice.Withdrawn
        }, item);
    }

    public Task<bool> Withdraw(Guid owner, Guid id) => AtomicAsync(async () =>
    {
        var p = await Lock(owner);
        var item = await Cases.SingleOrDefaultAsync(x => x.Id == id && x.OwnerId == owner && x.State == Outcome.Pending);
        if (item == null) return false;
        await Close(item, p.Subject, Outcome.Withdrawn);
        return true;
    });

    public Task<bool> Residence(Guid owner, int locality, bool move, Guid? expectedPending, DateTimeOffset? expectedApproval)
        => AtomicAsync(async () =>
    {
        var p = await Lock(owner);
        if (p.ResidenceLocked != move) return false;
        if (move)
        {
            var pending = await Cases.SingleOrDefaultAsync(x => x.OwnerId == owner && x.Kind == CheckType.Address
                && x.State == Outcome.Pending);
            if (pending?.Id != expectedPending || p.AddressApproved != expectedApproval) return false;
            if (pending != null) await Close(pending, p.Subject, Outcome.Withdrawn);
            p.PreviousAddress = p.AddressApproved != null;
            Notify(owner, Notice.Moved);
            Audit(p.Subject, "Moved");
        }
        p.ResidentialLocalityId = locality;
        return true;
    });

    public Task<bool> CorrectName(Guid owner, Func<Task<bool>> updateIdentity) => AtomicAsync(async () =>
    {
        var p = await Lock(owner);
        if (p.IsVerified || p.IdentityApproved != null || p.AddressApproved != null || !await updateIdentity()) return false;
        foreach (var item in await Cases.Where(x => x.OwnerId == owner && x.State == Outcome.Pending).ToListAsync())
            await Close(item, p.Subject, Outcome.Withdrawn);
        Audit(p.Subject, "Corrected registered name");
        return true;
    });

    public async Task CheckWaiting()
    {
        var cutoff = Now.AddHours(-48);
        var waiting = await Cases.Where(x => !x.Alerted && x.State == Outcome.Pending && x.Received < cutoff)
            .Select(x => new { x.OwnerId, x.Id }).ToListAsync();
        foreach (var key in waiting)
            await AtomicAsync(async () =>
            {
                await Lock(key.OwnerId);
                var item = await Cases.SingleAsync(x => x.Id == key.Id);
                if (item.Alerted || item.State != Outcome.Pending) return false;
                item.Alerted = true;
                Notify(item.OwnerId, Notice.Overdue, item);
                return true;
            });
    }

    public Task<bool> Permission(string admin, string target, bool grant) => AtomicAsync(async () =>
    {
        if (admin == target) { Audit(admin, "Denied self assignment"); return false; }
        var existing = await db.Set<ReviewerGrant>().FindAsync(target);
        if (grant && existing == null) db.Add(new ReviewerGrant { StaffId = target });
        if (!grant && existing != null)
        {
            db.Remove(existing);
            await Cases.Where(x => x.Reviewer == target).ExecuteUpdateAsync(set => set
                .SetProperty(x => x.Claim, (Guid?)null).SetProperty(x => x.Until, (DateTimeOffset?)null)
                .SetProperty(x => x.Reviewer, (string?)null));
        }
        Audit(admin, (grant ? "Granted to " : "Revoked from ") + target);
        return true;
    });

    private Task<bool> Allowed(string actor) => db.Set<ReviewerGrant>()
        .FromSql($"SELECT * FROM ReviewerGrant WITH (HOLDLOCK) WHERE StaffId = {actor}").AnyAsync();

    public Task<List<VerificationCase>?> Queue(string actor, string issuer) => AtomicAsync<List<VerificationCase>?>(async () =>
    {
        if (!await Allowed(actor)) { Audit(actor, "Denied queue"); return null; }
        return await Cases.AsNoTracking().Where(x => x.State == Outcome.Pending && db.Profiles.Any(p =>
            p.Id == x.OwnerId && p.Subject != actor && p.Issuer == issuer)).OrderBy(x => x.Received).ThenBy(x => x.Id)
            .ToListAsync();
    });

    private static void Release(VerificationCase item)
    {
        item.Reviewer = null;
        item.Claim = null;
        item.Until = null;
    }

    public Task<ReviewResult?> Review(string actor, string issuer, Guid id, Guid? token, ReviewAction action,
        string? reason = null, string? note = null, int position = 0, bool confirmed = false)
        => AtomicAsync<ReviewResult?>(async () =>
    {
        if (!await Allowed(actor)) { Audit(actor, $"Denied {action}"); return null; }
        var owner = await Cases.Where(x => x.Id == id).Select(x => (Guid?)x.OwnerId).SingleOrDefaultAsync();
        if (owner == null) { Audit(actor, "Unknown case"); return null; }
        var p = await Lock(owner.Value);
        var item = await Cases.SingleAsync(x => x.Id == id);
        var active = item.Until > Now;
        if (!IsReviewable(p, item, actor, issuer) || !HoldsRightToAct(item, actor, token, action, active))
        {
            Audit(actor, $"Denied {action}", item);
            return null;
        }

        byte[]? bytes = null;
        int count = 0;
        switch (action)
        {
            case ReviewAction.Claim:
                item.Claim = Guid.NewGuid();
                item.Reviewer = actor;
                goto case ReviewAction.Renew;
            case ReviewAction.Renew:
                item.Until = Now.AddMinutes(15);
                break;
            case ReviewAction.Exit:
                Release(item);
                break;
            case ReviewAction.View:
                count = await db.Set<EvidencePage>().CountAsync(x => x.CaseId == id);
                break;
            case ReviewAction.Read:
                bytes = await db.Set<EvidencePage>().Where(x => x.CaseId == id && x.Position == position)
                    .Select(x => x.Image).SingleOrDefaultAsync();
                break;
            case ReviewAction.Approve:
                if (!confirmed) return null;
                    await ApproveAsync(item, actor, p);
                break;
            case ReviewAction.Reject:
                note = note?.Trim();
                if (!IsValidRejection(reason, note)) return null;
                item.Reason = reason;
                item.Note = note;
                await Close(item, actor, Outcome.Rejected);
                break;
            case ReviewAction.Check: break;
            default: return null;
        }
        if (IsAuditedHere(action))
            Audit(actor, action == ReviewAction.Read ? $"Read page {position}" : action.ToString(), item);
        return new ReviewResult(item, p.Subject, item.Kind == CheckType.Address ? p.ResidentialLocalityId : null, count, bytes);
    });

    // Only another member's pending check from this issuer can be reviewed.
    private static bool IsReviewable(SharingProfile owner, VerificationCase item, string actor, string issuer) =>
        owner.Issuer == issuer && owner.Subject != actor && !string.IsNullOrWhiteSpace(owner.Subject) &&
        item.State == Outcome.Pending;

    // A claim is refused only while someone else holds a live claim, so a reviewer may reclaim their own live
    // case (double-click, refresh); the new token retires the old page so its late Exit beacon cannot release
    // the new claim. Every other action needs the caller's own live claim and its current token.
    private static bool HoldsRightToAct(VerificationCase item, string actor, Guid? token, ReviewAction action,
        bool active) =>
        action == ReviewAction.Claim
            ? !active || item.Reviewer == actor
            : active && token != null && item.Claim == token && item.Reviewer == actor;

    private async Task ApproveAsync(VerificationCase item, string actor, SharingProfile profile)
    {
        await Close(item, actor, Outcome.Approved);
        if (item.Kind == CheckType.Identity) profile.IdentityApproved = item.Closed;
        else { profile.AddressApproved = item.Closed; profile.PreviousAddress = false; }
        profile.IsVerified = true;
    }

    private static bool IsValidRejection([NotNullWhen(true)] string? reason, string? trimmedNote) =>
        reason != null && Reasons.Contains(reason) && !(trimmedNote?.Length > 240) &&
        (reason != "Other" || !string.IsNullOrEmpty(trimmedNote));

    // Approve and Reject are audited when Close records the outcome. Check writes nothing.
    private static bool IsAuditedHere(ReviewAction action) =>
        action is not (ReviewAction.Check or ReviewAction.Approve or ReviewAction.Reject);
}

public enum ReviewAction { Claim, Renew, Exit, View, Read, Approve, Reject, Check }
public record ReviewResult(VerificationCase Item, string Subject, int? Locality, int Count, byte[]? Image);
