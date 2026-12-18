using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

public interface ICounterpartySuspensionNotifier
{
    Task NotifyAsync(Guid memberId, Guid suspensionId, CancellationToken ct);
}

// M6/M7 will supply the active requests and conversations.
public sealed class NoCounterparties : ICounterpartySuspensionNotifier
{
    public Task NotifyAsync(Guid memberId, Guid suspensionId, CancellationToken ct) => Task.CompletedTask;
}

public enum EscalationDecision { Warn, Return }

public sealed partial class ModerationWorkflow
{
    private static readonly TimeZoneInfo Dublin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Dublin");

    // Serialize direct and case-based decisions on the same Member, even when no history exists yet.
    private Task<SharingProfile?> LockMemberAsync(string actor, string issuer, Guid memberId, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(actor) || string.IsNullOrWhiteSpace(issuer)
            ? Task.FromResult<SharingProfile?>(null)
            : db.Profiles.FromSql($"SELECT * FROM Profiles WITH (UPDLOCK) WHERE Id = {memberId}")
                .SingleOrDefaultAsync(p => p.Issuer == issuer && p.Subject != actor, ct);

    private async Task<ModerationCase?> LockEscalationAsync(
        string actor, string issuer, Guid memberId, Guid caseId, CancellationToken ct)
    {
        var item = await LockCaseAsync(caseId, ct);
        // A conversation case names the reported Member as its subject owner, and the exchange as its subject.
        if (item is not { State: ModerationCaseState.Escalated } || item.SubjectOwnerId != memberId ||
            !(item.SubjectKind == ReportSubjectKind.Conversation ||
              (item.SubjectKind == ReportSubjectKind.Profile && item.SubjectId == memberId))) return null;
        return IsInvolved(item, await ResolveStaffMemberProfileIdAsync(actor, issuer, ct)) ? null : item;
    }

    public async Task<bool> SuspendMemberAsync(string actor, string issuer, Guid memberId, Guid? caseId,
        string? reason, ICounterpartySuspensionNotifier notifier, CancellationToken ct = default)
    {
        if (ValidateReason(reason) is not { } text) return false;
        var suspensionId = await db.AtomicAsync<Guid?>(async () =>
        {
            var item = caseId is Guid id ? await LockEscalationAsync(actor, issuer, memberId, id, ct) : null;
            if (caseId.HasValue && item == null) return null;
            var member = await LockMemberAsync(actor, issuer, memberId, ct);
            if (member == null || member.Suspended) return null;

            var now = Now;
            var suspension = new MemberSuspension
            {
                MemberProfileId = memberId, CaseId = caseId, Reason = text, SuspendedBy = actor,
                SuspendedAt = now, RetainUntilUtc = now.AddYears(_options.SuspensionRetentionYears)
            };
            db.MemberSuspensions.Add(suspension);
            member.Suspended = true;
            member.SuspensionReason = text;
            member.SuspendedAt = now;

            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Dublin).DateTime);
            await db.Listings.Where(x => x.OwnerId == memberId && !x.Paused && !x.SuspensionHidden &&
                    x.ModerationStatus == ListingModerationStatus.None && (x.SpoilBy == null || x.SpoilBy >= today))
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.SuspensionHidden, true)
                    .SetProperty(x => x.Version, x => Guid.NewGuid()), ct);
            if (item != null) FinaliseMemberCase(item, actor, text, ModerationCaseState.UpheldSuspended);
            Audit(actor, "Suspended Member", caseId, memberId, text);
            return suspension.Id;
        });
        if (suspensionId == null) return false;
        // Never notify on rollback or during a database retry.
        await notifier.NotifyAsync(memberId, suspensionId.Value, ct);
        return true;
    }

    public Task<bool> ReinstateMemberAsync(string actor, string issuer, Guid memberId, Guid suspensionId,
        string? note, CancellationToken ct = default) => db.AtomicAsync(async () =>
    {
        var text = note?.Trim();
        if (text?.Length > 500) return false;
        var member = await LockMemberAsync(actor, issuer, memberId, ct);
        if (member is not { Suspended: true }) return false;
        var entry = await db.MemberSuspensions.SingleOrDefaultAsync(x =>
            x.Id == suspensionId && x.MemberProfileId == memberId && x.ReinstatedAt == null, ct);
        if (entry == null) return false;

        member.Suspended = false;
        member.SuspensionReason = null;
        member.SuspendedAt = null;
        entry.ReinstatedBy = actor;
        entry.ReinstatedAt = Now;
        entry.ReinstatementNote = string.IsNullOrEmpty(text) ? null : text;
        var until = entry.ReinstatedAt.Value.AddYears(_options.SuspensionRetentionYears);
        if (until > entry.RetainUntilUtc) entry.RetainUntilUtc = until;

        // Only remove this restriction. Expiry, pauses and moderation still apply independently.
        await db.Listings.Where(x => x.OwnerId == memberId && x.SuspensionHidden)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.SuspensionHidden, false)
                .SetProperty(x => x.Version, x => Guid.NewGuid()), ct);
        Notify(memberId, ActivityTarget.Reinstatement, memberId, "Your account has been reinstated.");
        Audit(actor, "Reinstated Member", entry.CaseId, memberId, entry.ReinstatementNote);
        return true;
    });

    public Task<bool> ResolveEscalationAsync(string actor, string issuer, Guid memberId, Guid caseId,
        EscalationDecision decision, string? reason, CancellationToken ct = default) => db.AtomicAsync(async () =>
    {
        if (!Enum.IsDefined(decision) || ValidateReason(reason) is not { } text) return false;
        var item = await LockEscalationAsync(actor, issuer, memberId, caseId, ct);
        if (item == null || await LockMemberAsync(actor, issuer, memberId, ct) == null) return false;
        if (decision == EscalationDecision.Return)
        {
            // The case is still open. Reporters hear only the eventual outcome.
            item.State = ModerationCaseState.Open;
            item.UpdatedAt = Now;
            item.EscalationNote = text;
            ClearClaim(item);
            Audit(actor, "Returned to Moderator", caseId, memberId, text);
        }
        else
        {
            FinaliseMemberCase(item, actor, text, ModerationCaseState.UpheldWarned);
            Audit(actor, "Issued formal warning", caseId, memberId, text);
        }
        return true;
    });

    private void FinaliseMemberCase(ModerationCase item, string actor, string reason, ModerationCaseState state)
    {
        item.State = state;
        item.ResolvedAt = item.UpdatedAt = Now;
        item.ResolvedBy = actor;
        item.ResolutionReason = reason;
        item.RetainUntilUtc = RetainCaseUntil;
        ClearClaim(item);
        if (state == ModerationCaseState.UpheldWarned)
        {
            var warning = new ModerationWarning
            {
                CaseId = item.Id, MemberProfileId = item.SubjectOwnerId, IssuedBy = actor,
                Reason = reason, IssuedAt = Now, RetainUntilUtc = RetainCaseUntil
            };
            db.ModerationWarnings.Add(warning);
            Notify(item.SubjectOwnerId, ActivityTarget.Warning, warning.Id, $"Formal warning: {reason}");
        }
        foreach (var reporter in item.Reports.Select(r => r.ReporterProfileId).Distinct())
            Notify(reporter, ActivityTarget.ReportOutcome, item.Id, "Your report was upheld and action was taken.");
    }
}
