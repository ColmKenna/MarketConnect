using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

// Moderator access to a reported private conversation. The content stays hidden until the claimant opens it, which
// is audited, and every later render of it is audited again. Access is per Moderator per case: it survives a release
// and a later reclaim by the same Moderator, but each view still needs a current claim. Parties aren't told.
public sealed partial class ModerationWorkflow
{
    public const string ConversationOpened = "ConversationOpened";
    public const string ConversationViewed = "ConversationViewed";

    // Only adds an audit row and never updates the case, so unlike the case decisions it has no concurrency conflict
    // to catch. The claim is checked under the case lock.
    public Task<bool> OpenConversationAsync(string actor, string issuer, Guid caseId, Guid claimToken,
        CancellationToken ct = default) =>
        db.AtomicAsync(async () =>
        {
            ModerationCase? item = await ValidateClaimedOpenCaseAsync(actor, issuer, caseId, claimToken, "OpenConversation",
                allowResubmission: false, ct);
            if (item == null) return false;
            if (item.SubjectKind != ReportSubjectKind.Conversation)
            {
                Audit(actor, "Denied OpenConversation", item.Id, item.SubjectOwnerId);
                return false;
            }

            // Opening twice records nothing new: the first entry already grants this Moderator access.
            if (!await HasOpenedAsync(item.Id, actor, ct))
                Audit(actor, ConversationOpened, item.Id, item.SubjectOwnerId, item.SubjectId.ToString());
            return true;
        });

    private Task<bool> HasOpenedAsync(Guid caseId, string actor, CancellationToken ct) =>
        db.ModerationAudits.AnyAsync(a => a.CaseId == caseId && a.Actor == actor && a.Action == ConversationOpened, ct);

    private Task<List<ConversationAccessEntry>> ConversationAccessAsync(Guid caseId, CancellationToken ct) =>
        db.ModerationAudits.AsNoTracking()
            .Where(a => a.CaseId == caseId && (a.Action == ConversationOpened || a.Action == ConversationViewed))
            .OrderBy(a => a.At).ThenBy(a => a.Id)
            .Select(a => new ConversationAccessEntry(a.Actor, a.Action == ConversationOpened, a.At))
            .ToListAsync(ct);

    // Called only for the claimant, inside the transaction that checked the claim, so the audit row and the
    // content it records are committed together.
    private async Task<ConversationTranscript?> ViewConversationAsync(ModerationCase item, string viewer, CancellationToken ct)
    {
        if (!await HasOpenedAsync(item.Id, viewer, ct)) return null;
        var exchange = await (from e in db.Exchanges.AsNoTracking()
                              join l in db.Listings on e.ListingId equals l.Id
                              where e.Id == item.SubjectId
                              select new { e.SeekerId, e.SharerId, e.State, l.Title }).SingleOrDefaultAsync(ct);
        if (exchange == null) return null;

        var names = await db.Profiles.AsNoTracking()
            .Where(p => p.Id == exchange.SeekerId || p.Id == exchange.SharerId)
            .ToDictionaryAsync(p => p.Id, p => p.ProfileName, ct);
        string Name(Guid id) => names.GetValueOrDefault(id, ExchangeRules.FormerMember);

        var messages = await db.ExchangeMessages.AsNoTracking()
            .Where(m => m.ExchangeId == item.SubjectId)
            .OrderBy(m => m.SentAt).ThenBy(m => m.Id)
            .Select(m => new { m.AuthorId, m.Body, m.SentAt })
            .ToListAsync(ct);
        var proposals = await db.TermsProposals.AsNoTracking()
            .Where(p => p.ExchangeId == item.SubjectId)
            .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
            .ToListAsync(ct);

        Audit(viewer, ConversationViewed, item.Id, item.SubjectOwnerId, item.SubjectId.ToString());
        return new ConversationTranscript(
            exchange.Title,
            Name(exchange.SeekerId),
            Name(exchange.SharerId),
            exchange.State,
            messages.Select(m => new ConversationMessage(Name(m.AuthorId), m.Body, m.SentAt)).ToList(),
            proposals.Select(p => new ConversationProposal(Name(p.ProposedById), p.State, p.IsChange, p.HandoverOn, p.ReturnBy,
                p.Quantity, p.InReturn, p.CreatedAt, p.RespondedAt)).ToList());
    }
}

public sealed record ConversationAccessEntry(string Actor, bool Opened, DateTimeOffset At);

public sealed record ConversationMessage(string Author, string Body, DateTimeOffset SentAt);

public sealed record ConversationProposal(
    string ProposedBy,
    ProposalState State,
    bool IsChange,
    DateOnly HandoverOn,
    DateOnly? ReturnBy,
    decimal? Quantity,
    string? InReturn,
    DateTimeOffset ProposedAt,
    DateTimeOffset? RespondedAt);

public sealed record ConversationTranscript(
    string ListingTitle,
    string SeekerName,
    string SharerName,
    ExchangeState State,
    IReadOnlyList<ConversationMessage> Messages,
    IReadOnlyList<ConversationProposal> Proposals);
