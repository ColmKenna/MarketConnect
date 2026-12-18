using System.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

// Init-only properties, not a positional record, so EF can filter and order on the projection.
// Party names are null when the profile no longer exists, so pages can show a former member.
public sealed record ExchangeSummary
{
    public Guid Id { get; init; }
    public Guid RequestId { get; init; }
    public Guid ListingId { get; init; }
    public required string ListingTitle { get; init; }
    public OfferKind Kind { get; init; }
    // The listed produce amount and unit, which bound a proposed quantity.
    public decimal? ListingQuantity { get; init; }
    public string? ListingUnit { get; init; }
    // The request's dates, which pre-fill the first proposal.
    public DateOnly RequestFrom { get; init; }
    public DateOnly? RequestUntil { get; init; }
    public Guid SeekerId { get; init; }
    public string? SeekerName { get; init; }
    public Guid SharerId { get; init; }
    public string? SharerName { get; init; }
    public ExchangeState State { get; init; }
    public DateTimeOffset OpenedAt { get; init; }
    public Guid? AgreedProposalId { get; init; }
    public DateTimeOffset? AgreedAt { get; init; }
    public Guid? FirstConfirmedById { get; init; }
    public DateTimeOffset? LoanStartedAt { get; init; }
    public DateOnly? DueOn { get; init; }
    public DateTimeOffset? ReturnReportedAt { get; init; }
    public DateTimeOffset? EndedAt { get; init; }
    public Guid? EndedById { get; init; }
    public ExchangeEndReason? EndReason { get; init; }
    public string? EndDetail { get; init; }
    public Guid Version { get; init; }
    public bool IsActive => ExchangeRules.ActiveStates.Contains(State);
}

// A listing held by an active exchange. ExpectedBack is the loan's due date, or before handover the agreed
// return-by date, when an item exchange has one. OnLoan says the item has been handed over.
public sealed record ListingHold(DateOnly? ExpectedBack, bool OnLoan = false);

// The terms a party proposes. Fields that don't apply to the listing's kind are ignored.
public sealed record TermsInput(DateOnly? HandoverOn, DateOnly? ReturnBy, decimal? Quantity, string? InReturn);

// Everything said and proposed in an exchange, oldest first.
public sealed record ExchangeHistory(IReadOnlyList<ExchangeMessage> Messages, IReadOnlyList<TermsProposal> Proposals);

// The result of a party's action on an exchange. NotFound covers anyone who may not take the action.
// OnLoan refuses cancelling a loan: it ends when the Sharer confirms the return.
public enum ExchangeActionOutcome { Done, NotFound, Invalid, Ended, NoLongerActive, Replaced, Changed, OnLoan }

public sealed record ExchangeActionResult(ExchangeActionOutcome Outcome, IReadOnlyList<string> Errors)
{
    public IReadOnlyList<FieldError> FieldErrors { get; init; } = [];

    public static ExchangeActionResult Of(ExchangeActionOutcome outcome) => new(outcome, []);
    public static ExchangeActionResult Invalid(IReadOnlyList<string> errors) => new(ExchangeActionOutcome.Invalid, errors);
    public static ExchangeActionResult Invalid(IReadOnlyList<FieldError> fieldErrors) =>
        new(ExchangeActionOutcome.Invalid, fieldErrors.Select(e => e.Message).ToList()) { FieldErrors = fieldErrors };
}

public sealed partial class ExchangeWorkflow(MarketConnectDbContext db, TimeProvider time)
{
    // Lists show the most recent exchanges only. Paging arrives if real volumes need it.
    public const int ListLimit = 100;
    // Exchanges closed per clock run. Anything left over is picked up a minute later.
    public const int SweepBatch = 200;
    // The message alert's summary starts with this, which is how a later message finds the alert to replace.
    public const string MessageAlertPrefix = "New messages from ";

    public DateTimeOffset Now => time.GetUtcNow();
    public DateOnly Today => ListingVisibility.Today(time);

    private IQueryable<ExchangeSummary> Summaries() =>
        from e in db.Exchanges.AsNoTracking()
        join l in db.Listings on e.ListingId equals l.Id
        join r in db.ListingRequests on e.RequestId equals r.Id
        from seeker in db.Profiles.Where(p => p.Id == e.SeekerId).DefaultIfEmpty()
        from sharer in db.Profiles.Where(p => p.Id == e.SharerId).DefaultIfEmpty()
        select new ExchangeSummary
        {
            Id = e.Id, RequestId = e.RequestId, ListingId = e.ListingId, ListingTitle = l.Title, Kind = l.Kind,
            ListingQuantity = l.Quantity, ListingUnit = e.ListingUnit ?? l.Unit, RequestFrom = r.From, RequestUntil = r.Until,
            SeekerId = e.SeekerId, SeekerName = seeker == null ? null : seeker.ProfileName,
            SharerId = e.SharerId, SharerName = sharer == null ? null : sharer.ProfileName,
            State = e.State, OpenedAt = e.OpenedAt, AgreedProposalId = e.AgreedProposalId, AgreedAt = e.AgreedAt,
            FirstConfirmedById = e.FirstConfirmedById,
            LoanStartedAt = e.LoanStartedAt, DueOn = e.DueOn, ReturnReportedAt = e.ReturnReportedAt,
            EndedAt = e.EndedAt, EndedById = e.EndedById, EndReason = e.EndReason, EndDetail = e.EndDetail,
            Version = e.Version
        };

    // Only the Seeker and the Sharer may see an exchange. Everyone else gets nothing.
    public Task<ExchangeSummary?> LoadForPartyAsync(Guid memberId, Guid exchangeId, CancellationToken ct = default) =>
        Summaries().Where(e => e.Id == exchangeId && (e.SeekerId == memberId || e.SharerId == memberId))
            .SingleOrDefaultAsync(ct);

    // Callers load the exchange through LoadForPartyAsync first, so the history is only read for a party.
    public async Task<ExchangeHistory> HistoryAsync(Guid exchangeId, CancellationToken ct = default) =>
        new(await db.ExchangeMessages.AsNoTracking().Where(m => m.ExchangeId == exchangeId)
                .OrderBy(m => m.SentAt).ThenBy(m => m.Id).ToListAsync(ct),
            await db.TermsProposals.AsNoTracking().Where(p => p.ExchangeId == exchangeId)
                .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).ToListAsync(ct));

    // Whether anyone may see that a listing is held, and when it's expected back. Reveals no party or other terms.
    public Task<ListingHold?> HoldAsync(Guid listingId, CancellationToken ct = default) =>
        (from e in db.Exchanges.AsNoTracking().Where(ExchangeRules.IsActive)
         where e.ListingId == listingId
         from agreed in db.TermsProposals.Where(p => p.Id == e.AgreedProposalId).DefaultIfEmpty()
         select new ListingHold(e.DueOn ?? (agreed == null ? null : agreed.ReturnBy), e.State == ExchangeState.OnLoan))
        .SingleOrDefaultAsync(ct);

    // Active exchanges first, then the most recently opened.
    public Task<List<ExchangeSummary>> ListForMemberAsync(Guid memberId, CancellationToken ct = default) =>
        Summaries().Where(e => e.SeekerId == memberId || e.SharerId == memberId)
            .OrderBy(e => ExchangeRules.ActiveStates.Contains(e.State) ? 0 : 1)
            .ThenByDescending(e => e.OpenedAt).ThenBy(e => e.Id)
            .Take(ListLimit).ToListAsync(ct);

    // Proposed terms must fit the listing. When changing agreed terms, an unchanged handover date may be in the past,
    // so a return date can still be moved after the handover.
    public static IReadOnlyList<string> ValidateTerms(TermsInput input, OfferKind kind, decimal? listedQuantity,
        string? unit, DateOnly today, DateOnly? agreedHandover) =>
        ValidateTermsFields(input, kind, listedQuantity, unit, today, agreedHandover).Select(e => e.Message).ToList();

    public static IReadOnlyList<FieldError> ValidateTermsFields(TermsInput input, OfferKind kind, decimal? listedQuantity,
        string? unit, DateOnly today, DateOnly? agreedHandover)
    {
        List<FieldError> errors = [];
        if (input.HandoverOn is not { } handover) errors.Add(new(nameof(TermsInput.HandoverOn), "Choose a handover date."));
        else if (handover != agreedHandover)
        {
            if (handover < today) errors.Add(new(nameof(TermsInput.HandoverOn), "Choose today or a later handover date."));
            else if (handover > today.AddDays(ExchangeRules.HandoverLatestDays))
                errors.Add(new(nameof(TermsInput.HandoverOn), $"Choose a handover date within the next {ExchangeRules.HandoverLatestDays} days."));
        }

        if (kind == OfferKind.Item)
        {
            if (input.ReturnBy is not { } returnBy) errors.Add(new(nameof(TermsInput.ReturnBy), "Choose a return-by date."));
            else if (input.HandoverOn is { } start && returnBy < start)
                errors.Add(new(nameof(TermsInput.ReturnBy), "The return-by date must be on or after the handover date."));
        }
        else if (QuantityError(input.Quantity, listedQuantity, unit) is { } quantityError)
            errors.Add(new(nameof(TermsInput.Quantity), quantityError));

        if ((input.InReturn?.Trim().Length ?? 0) > ExchangeRules.InReturnMaxLength)
            errors.Add(new(nameof(TermsInput.InReturn), $"Keep what you offer in return to {ExchangeRules.InReturnMaxLength} characters or fewer."));
        return errors;
    }

    // Produce only. A listed quantity caps the request, and a blank quantity is allowed only without one.
    private static string? QuantityError(decimal? quantity, decimal? listedQuantity, string? unit)
    {
        if (listedQuantity is { } listed && (quantity is null or <= 0 || quantity > listed))
            return $"Enter a quantity more than 0 and no more than {listed:0.###} {unit}".TrimEnd() + ".";
        if (quantity <= 0) return "Enter a quantity more than 0, or leave it blank.";
        if (quantity is not { } requested || ExchangeRules.ValidQuantity(requested, unit)) return null;
        return requested > ExchangeRules.MaxQuantity ? "Enter a quantity no greater than 999,999,999.999."
            : ExchangeRules.WholeUnits(unit) ? "Use a whole number for individual items and bunches."
            : "Use up to three decimal places for the quantity.";
    }

    public static IReadOnlyList<string> ValidateMessage(string? body) =>
        ValidateMessageFields(body).Select(e => e.Message).ToList();

    public static IReadOnlyList<FieldError> ValidateMessageFields(string? body)
    {
        var text = body?.Trim() ?? "";
        if (text.Length == 0) return [new("Body", "Write a message.")];
        return text.Length > ExchangeRules.MessageMaxLength
            ? [new("Body", $"Keep your message to {ExchangeRules.MessageMaxLength:N0} characters or fewer.")]
            : [];
    }

    // Ending a negotiation needs no reason. Cancelling agreed terms does, because the other party is told why.
    public static IReadOnlyList<string> ValidateEnd(ExchangeState state, ExchangeEndReason? reason, string? detail) =>
        ValidateEndFields(state, reason, detail).Select(e => e.Message).ToList();

    public static IReadOnlyList<FieldError> ValidateEndFields(ExchangeState state, ExchangeEndReason? reason, string? detail)
    {
        List<FieldError> errors = [];
        if (reason is { } chosen && !Enum.IsDefined(chosen)) errors.Add(new("EndReason", "Choose a reason from the list."));
        else if (reason is null && state == ExchangeState.Agreed) errors.Add(new("EndReason", "Choose a reason for cancelling."));
        if ((detail?.Trim().Length ?? 0) > ExchangeRules.EndDetailMaxLength)
            errors.Add(new("EndDetail", $"Keep the detail to {ExchangeRules.EndDetailMaxLength} characters or fewer."));
        return errors;
    }

    // Either party may end an active exchange they have seen the latest version of. A negotiation is abandoned and agreed
    // terms are cancelled. The hold ends with the active state, and any pending proposal is withdrawn with it.
    public async Task<ExchangeActionResult> EndAsync(Guid memberId, Guid exchangeId, Guid exchangeVersion,
        ExchangeEndReason? reason, string? detail, CancellationToken ct = default)
    {
        try
        {
            return await AtomicAsync(async () =>
            {
                if (await ActAsync(memberId, exchangeId, ct, windDown: true) is not { } acting)
                    return ExchangeActionResult.Of(ExchangeActionOutcome.NotFound);
                if (acting.Refusal is { } refusal) return ExchangeActionResult.Of(refusal);
                var exchange = acting.Exchange;
                if (exchange.State == ExchangeState.OnLoan) return ExchangeActionResult.Of(ExchangeActionOutcome.OnLoan);
                if (exchange.Version != exchangeVersion) return ExchangeActionResult.Of(ExchangeActionOutcome.Changed);
                if (ValidateEndFields(exchange.State, reason, detail) is { Count: > 0 } errors)
                    return ExchangeActionResult.Invalid(errors);

                var now = Now;
                var cancelling = exchange.State == ExchangeState.Agreed;
                var text = detail?.Trim();
                exchange.State = cancelling ? ExchangeState.Cancelled : ExchangeState.Abandoned;
                exchange.EndedAt = now;
                exchange.EndedById = memberId;
                exchange.EndReason = reason;
                exchange.EndDetail = string.IsNullOrEmpty(text) ? null : text;
                exchange.Version = Guid.NewGuid();
                // Withdrawn at the moment the exchange ended, which is how the page tells it apart from a withdrawal.
                await db.TermsProposals.Where(p => p.ExchangeId == exchangeId && p.State == ProposalState.Pending)
                    .ForEachAsync(p => { p.State = ProposalState.Withdrawn; p.RespondedAt = now; }, ct);
                db.Add(Alert(acting.CounterpartyId, exchangeId, cancelling
                    ? $"{acting.ActorName} cancelled the exchange for “{acting.Title}”: {ReasonText(reason!.Value)}"
                    : $"{acting.ActorName} ended the negotiation for “{acting.Title}”", seen: false));
                return ExchangeActionResult.Of(ExchangeActionOutcome.Done);
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return ExchangeActionResult.Of(ExchangeActionOutcome.Changed);
        }
    }

    // Active exchanges that suspension or listing removal may close. Matches ExchangeRules.TrackedToReturn, which
    // CloseLockedAsync rechecks under the lock.
    private IQueryable<Exchange> Closable() =>
        db.Exchanges.AsNoTracking().Where(ExchangeRules.IsActive)
            .Where(e => e.State != ExchangeState.OnLoan && !(e.State == ExchangeState.Agreed && e.FirstConfirmedById != null &&
                db.Listings.Any(l => l.Id == e.ListingId && l.Kind == OfferKind.Item)));

    // Wind-down access: a suspended Member keeps their own item exchanges tracked to the return, so the item can find
    // its way home. Matches ExchangeRules.TrackedToReturn. The suspension middleware, /Suspended and the actions all
    // use this one predicate, decided from the database on each request.
    public IQueryable<ExchangeSummary> WindDownFor(Guid memberId) =>
        Summaries().Where(e => (e.SeekerId == memberId || e.SharerId == memberId) && (e.State == ExchangeState.OnLoan ||
            (e.State == ExchangeState.Agreed && e.FirstConfirmedById != null && e.Kind == OfferKind.Item)));

    public Task<bool> HasWindDownAccessAsync(Guid memberId, Guid exchangeId, CancellationToken ct = default) =>
        WindDownFor(memberId).AnyAsync(e => e.Id == exchangeId, ct);

    // Tells the other party of each of a newly suspended Member's tracked items that the exchange continues. The
    // alert never gives a reason, never goes to a suspended party, and is sent once per suspension.
    public async Task AlertWindDownAsync(Guid memberId, CancellationToken ct = default)
    {
        var ids = await WindDownFor(memberId).Select(e => e.Id).ToListAsync(ct);
        foreach (var id in ids)
            await AtomicAsync(async () =>
            {
                if (await ActAsync(memberId, id, ct, windDown: true) is not { Refusal: null } acting) return false;
                var exchange = acting.Exchange;
                if (!ExchangeRules.TrackedToReturn(exchange.State, exchange.FirstConfirmedById, acting.Kind)) return false;
                var parties = await db.Profiles.AsNoTracking().Where(p => p.Id == memberId || p.Id == acting.CounterpartyId)
                    .Select(p => new { p.Id, p.Suspended, p.SuspendedAt }).ToListAsync(ct);
                if (parties.SingleOrDefault(p => p.Id == memberId) is not { Suspended: true } member ||
                    parties.SingleOrDefault(p => p.Id == acting.CounterpartyId) is not { Suspended: false }) return false;
                var text = WindDownText(exchange.State, acting.IsSharer, acting.Title, acting.ActorName);
                var since = member.SuspendedAt ?? DateTimeOffset.MinValue;
                if (await db.Set<ActivityEntry>().AnyAsync(a => a.OwnerId == acting.CounterpartyId && a.TargetId == id &&
                        a.Target == ActivityTarget.Exchange && a.Summary == text && a.At >= since, ct)) return false;
                db.Add(Alert(acting.CounterpartyId, id, text, seen: false));
                return true;
            });
    }

    // Addressed to the active party. suspendedIsSharer says which side the suspended Member is on.
    private static string WindDownText(ExchangeState state, bool suspendedIsSharer, string title, string suspendedName) =>
        state != ExchangeState.OnLoan
            ? $"The exchange for “{title}” continues. You can still confirm the handover, cancel it or message {suspendedName}."
            : suspendedIsSharer
                ? $"The loan of “{title}” continues. Arrange its return with {suspendedName} in the exchange conversation, then report it returned."
                : $"The loan of “{title}” continues. You can still message {suspendedName}, extend the loan or confirm its return.";

    // Closes a suspended Member's active exchanges as soon as the suspension commits. Each exchange closes in its own
    // transaction, so a failure part-way leaves the rest for the clock.
    public async Task CloseForMemberAsync(Guid memberId, CancellationToken ct = default)
    {
        var ids = await Closable()
            .Where(e => e.SeekerId == memberId || e.SharerId == memberId)
            .Select(e => e.Id).ToListAsync(ct);
        foreach (var id in ids) await AtomicAsync(() => CloseLockedAsync(id, ct));
    }

    // Closes active exchanges that the suspension notifier missed, and those whose listing was removed or hidden.
    // A paused listing, or produce past its spoil-by date, doesn't end an exchange. Neither does anything end an item
    // tracked to its return.
    public async Task SweepAsync(CancellationToken ct = default)
    {
        var ids = await Closable()
            .Where(e => db.Profiles.Any(p => (p.Id == e.SeekerId || p.Id == e.SharerId) && p.Suspended)
                        || db.Listings.Any(l => l.Id == e.ListingId &&
                                                (l.ModerationStatus != ListingModerationStatus.None || l.SuspensionHidden)))
            .OrderBy(e => e.OpenedAt).Select(e => e.Id).Take(SweepBatch).ToListAsync(ct);
        foreach (var id in ids) await AtomicAsync(() => CloseLockedAsync(id, ct));
        await RemindOutstandingAsync(ct);
        await SweepLoansAsync(ct);
    }

    // Rechecked under the lock, so the notifier and the clock close each exchange once. The alert gives no reason, and
    // a suspended party isn't alerted.
    private async Task<bool> CloseLockedAsync(Guid exchangeId, CancellationToken ct)
    {
        var exchange = await db.Exchanges.FromSql($"SELECT * FROM Exchanges WITH (UPDLOCK) WHERE Id = {exchangeId}")
            .SingleOrDefaultAsync(ct);
        if (exchange == null || !ExchangeRules.ActiveStates.Contains(exchange.State)) return false;
        var suspended = await db.Profiles.Where(p => (p.Id == exchange.SeekerId || p.Id == exchange.SharerId) && p.Suspended)
            .Select(p => p.Id).ToListAsync(ct);
        var listing = await db.Listings.Where(l => l.Id == exchange.ListingId)
            .Select(l => new { l.Title, l.Kind, Removed = l.ModerationStatus != ListingModerationStatus.None || l.SuspensionHidden })
            .SingleAsync(ct);
        if (ExchangeRules.TrackedToReturn(exchange.State, exchange.FirstConfirmedById, listing.Kind)) return false;
        ExchangeCloseCause cause;
        if (suspended.Contains(exchange.SeekerId)) cause = ExchangeCloseCause.SeekerSuspended;
        else if (suspended.Contains(exchange.SharerId)) cause = ExchangeCloseCause.SharerSuspended;
        else if (listing.Removed) cause = ExchangeCloseCause.ListingUnavailable;
        else return false;

        var now = Now;
        exchange.State = ExchangeState.Closed;
        exchange.CloseCause = cause;
        exchange.EndedAt = now;
        exchange.Version = Guid.NewGuid();
        await db.TermsProposals.Where(p => p.ExchangeId == exchangeId && p.State == ProposalState.Pending)
            .ForEachAsync(p => { p.State = ProposalState.Withdrawn; p.RespondedAt = now; }, ct);
        foreach (var party in new[] { exchange.SeekerId, exchange.SharerId }.Where(p => !suspended.Contains(p)))
            db.Add(Alert(party, exchangeId, $"Your exchange for “{listing.Title}” is no longer active", seen: false));
        return true;
    }

    // The wording of an end reason, shared by the alert and the exchange page.
    public static string ReasonText(ExchangeEndReason reason) => reason switch
    {
        ExchangeEndReason.PlansChanged => "Plans changed",
        ExchangeEndReason.NoLongerAvailable => "No longer available",
        ExchangeEndReason.CouldNotAgree => "Couldn't agree on arrangements",
        _ => "Other"
    };

    private IQueryable<ActivityEntry> UnseenMessages(Guid memberId, Guid exchangeId) =>
        db.Set<ActivityEntry>().Where(a => a.OwnerId == memberId && !a.Seen &&
            a.Target == ActivityTarget.Exchange && a.TargetId == exchangeId &&
            a.Summary != null && a.Summary.StartsWith(MessageAlertPrefix));

    public Task<long?> UnseenMessageIdAsync(Guid memberId, Guid exchangeId, CancellationToken ct) =>
        UnseenMessages(memberId, exchangeId).Select(a => (long?)a.Id).SingleOrDefaultAsync(ct);

    public Task MarkMessageSeenAsync(Guid memberId, Guid exchangeId, long alertId, CancellationToken ct) =>
        UnseenMessages(memberId, exchangeId).Where(a => a.Id == alertId)
            .ExecuteUpdateAsync(set => set.SetProperty(a => a.Seen, true), ct);

    // Messages don't check or change the exchange version, so chatting never makes an open proposal form stale.
    // The exchange row is still locked, so two messages can't both add a message alert.
    public async Task<ExchangeActionResult> SendMessageAsync(Guid memberId, Guid exchangeId, string? body,
        CancellationToken ct = default)
    {
        return await AtomicAsync(async () =>
        {
            if (await ActAsync(memberId, exchangeId, ct, windDown: true) is not { } acting)
                return ExchangeActionResult.Of(ExchangeActionOutcome.NotFound);
            if (acting.Refusal is { } refusal) return ExchangeActionResult.Of(refusal);

            if (ValidateMessageFields(body) is { Count: > 0 } errors) return ExchangeActionResult.Invalid(errors);
            db.ExchangeMessages.Add(new ExchangeMessage
                { ExchangeId = exchangeId, AuthorId = memberId, Body = body!.Trim(), SentAt = Now });
            // One unseen message alert per recipient and exchange: a newer message replaces it, so it moves to the top.
            var unseen = await UnseenMessages(acting.CounterpartyId, exchangeId).ToListAsync(ct);
            db.RemoveRange(unseen);
            db.Add(Alert(acting.CounterpartyId, exchangeId, MessageAlertPrefix + acting.ActorName, seen: false));
            return ExchangeActionResult.Of(ExchangeActionOutcome.Done);
        });
    }

    // A new proposal replaces any pending one. The proposer must have seen the latest terms, so the exchange version
    // they proposed against must still be current. Proposing after agreement proposes a change.
    public async Task<ExchangeActionResult> ProposeAsync(Guid memberId, Guid exchangeId, Guid exchangeVersion,
        TermsInput input, CancellationToken ct = default)
    {
        try
        {
            return await AtomicAsync(async () =>
            {
                if (await ActAsync(memberId, exchangeId, ct) is not { } acting) return ExchangeActionResult.Of(ExchangeActionOutcome.NotFound);
                if (acting.Refusal is { } refusal) return ExchangeActionResult.Of(refusal);
                var exchange = acting.Exchange;
                if (exchange.FirstConfirmedById != null || exchange.Version != exchangeVersion)
                    return ExchangeActionResult.Of(ExchangeActionOutcome.Changed);

                var listing = await db.Listings.AsNoTracking().Where(l => l.Id == exchange.ListingId)
                    .Select(l => new { l.Kind, l.Quantity, l.Unit }).SingleAsync(ct);
                var agreedHandover = await db.TermsProposals.Where(p => p.Id == exchange.AgreedProposalId)
                    .Select(p => (DateOnly?)p.HandoverOn).SingleOrDefaultAsync(ct);
                var errors = ValidateTermsFields(input, listing.Kind, listing.Quantity, listing.Unit,
                    ListingVisibility.Today(time), agreedHandover);
                if (errors.Count > 0) return ExchangeActionResult.Invalid(errors);

                // Saved before the new proposal is added, so the one-pending index never sees two.
                await db.TermsProposals.Where(p => p.ExchangeId == exchangeId && p.State == ProposalState.Pending)
                    .ForEachAsync(p => { p.State = ProposalState.Replaced; p.RespondedAt = Now; }, ct);
                await db.SaveChangesAsync(ct);

                var isChange = exchange.State == ExchangeState.Agreed;
                var inReturn = input.InReturn?.Trim();
                db.TermsProposals.Add(new TermsProposal
                {
                    ExchangeId = exchangeId,
                    ProposedById = memberId,
                    HandoverOn = input.HandoverOn!.Value,
                    ReturnBy = listing.Kind == OfferKind.Item ? input.ReturnBy : null,
                    Quantity = listing.Kind == OfferKind.Produce ? input.Quantity : null,
                    InReturn = string.IsNullOrEmpty(inReturn) ? null : inReturn,
                    IsChange = isChange,
                    State = ProposalState.Pending,
                    CreatedAt = Now
                });
                exchange.Version = Guid.NewGuid();
                db.Add(Alert(acting.CounterpartyId, exchangeId, isChange
                    ? $"{acting.ActorName} proposed a change to the terms for “{acting.Title}”"
                    : $"{acting.ActorName} proposed terms for “{acting.Title}”", seen: false));
                return ExchangeActionResult.Of(ExchangeActionOutcome.Done);
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return ExchangeActionResult.Of(ExchangeActionOutcome.Changed);
        }
    }

    // Only the counterparty may answer, and only a proposal that is still pending: naming the proposal means a
    // replaced or withdrawn one can't be accepted. Accepting makes it the agreed terms.
    public Task<ExchangeActionResult> RespondAsync(Guid memberId, Guid proposalId, bool accept,
        CancellationToken ct = default) =>
        OnProposalAsync(memberId, proposalId, proposerActs: false, ct, (acting, proposal) =>
        {
            var exchange = acting.Exchange;
            proposal.State = accept ? ProposalState.Accepted : ProposalState.Declined;
            proposal.RespondedAt = Now;
            exchange.Version = Guid.NewGuid();
            if (accept)
            {
                exchange.State = ExchangeState.Agreed;
                exchange.AgreedProposalId = proposal.Id;
                exchange.AgreedAt = Now;
            }
            var what = (accept, proposal.IsChange) switch
            {
                (true, false) => $"{acting.ActorName} agreed the terms for “{acting.Title}”",
                (true, true) => $"{acting.ActorName} accepted your change to the terms for “{acting.Title}”",
                (false, false) => $"{acting.ActorName} declined your proposed terms for “{acting.Title}”",
                (false, true) => $"{acting.ActorName} declined your proposed change to the terms for “{acting.Title}”"
            };
            db.Add(Alert(proposal.ProposedById, exchange.Id, what, seen: false));
        });

    // Only the proposer may withdraw a pending proposal. Agreed terms, if any, stay as they are. No one is alerted.
    public Task<ExchangeActionResult> WithdrawAsync(Guid memberId, Guid proposalId, CancellationToken ct = default) =>
        OnProposalAsync(memberId, proposalId, proposerActs: true, ct, (acting, proposal) =>
        {
            proposal.State = ProposalState.Withdrawn;
            proposal.RespondedAt = Now;
            acting.Exchange.Version = Guid.NewGuid();
        });

    private async Task<ExchangeActionResult> OnProposalAsync(Guid memberId, Guid proposalId, bool proposerActs,
        CancellationToken ct, Action<Acting, TermsProposal> act)
    {
        try
        {
            return await AtomicAsync(async () =>
            {
                var exchangeId = await db.TermsProposals.Where(p => p.Id == proposalId)
                    .Select(p => (Guid?)p.ExchangeId).SingleOrDefaultAsync(ct);
                if (exchangeId is not { } id || await ActAsync(memberId, id, ct) is not { } acting)
                    return ExchangeActionResult.Of(ExchangeActionOutcome.NotFound);
                // Read after the exchange lock, so a proposal replaced by a committed counter is seen as replaced.
                var proposal = await db.TermsProposals.SingleAsync(p => p.Id == proposalId, ct);
                if ((proposal.ProposedById == memberId) != proposerActs)
                    return ExchangeActionResult.Of(ExchangeActionOutcome.NotFound);
                if (acting.Refusal is { } refusal) return ExchangeActionResult.Of(refusal);
                if (proposal.State != ProposalState.Pending) return ExchangeActionResult.Of(ExchangeActionOutcome.Replaced);
                act(acting, proposal);
                return ExchangeActionResult.Of(ExchangeActionOutcome.Done);
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return ExchangeActionResult.Of(ExchangeActionOutcome.Replaced);
        }
    }

    // The locked exchange, from a party's side. Refusal says why an ended exchange, or one with a suspended party or a
    // hidden listing, takes no more actions. With windDown, an item tracked to its return is exempt from the last two:
    // only its handover, loan, cancellation and message actions pass it.
    private sealed record Acting(Exchange Exchange, Guid CounterpartyId, string ActorName, string Title,
        OfferKind Kind, ExchangeActionOutcome? Refusal)
    {
        public bool IsSharer => Exchange.SharerId != CounterpartyId;
    }

    private async Task<Acting?> ActAsync(Guid memberId, Guid exchangeId, CancellationToken ct, bool windDown = false)
    {
        var exchange = await db.Exchanges.FromSql($"SELECT * FROM Exchanges WITH (UPDLOCK) WHERE Id = {exchangeId}")
            .SingleOrDefaultAsync(ct);
        if (exchange == null || (exchange.SeekerId != memberId && exchange.SharerId != memberId)) return null;
        var parties = await db.Profiles.AsNoTracking()
            .Where(p => p.Id == exchange.SeekerId || p.Id == exchange.SharerId)
            .Select(p => new { p.Id, p.ProfileName, p.Suspended }).ToListAsync(ct);
        var listing = await db.Listings.Where(l => l.Id == exchange.ListingId)
            .Select(l => new { l.Title, l.Kind, Removed = l.ModerationStatus != ListingModerationStatus.None || l.SuspensionHidden })
            .SingleAsync(ct);
        var continues = windDown && ExchangeRules.TrackedToReturn(exchange.State, exchange.FirstConfirmedById, listing.Kind);
        ExchangeActionOutcome? refusal =
            !ExchangeRules.ActiveStates.Contains(exchange.State) ? ExchangeActionOutcome.Ended
            : parties.Count != 2 ? ExchangeActionOutcome.NoLongerActive
            : !continues && (listing.Removed || parties.Any(p => p.Suspended)) ? ExchangeActionOutcome.NoLongerActive
            : null;
        var counterparty = exchange.SeekerId == memberId ? exchange.SharerId : exchange.SeekerId;
        var actor = parties.SingleOrDefault(p => p.Id == memberId)?.ProfileName ?? ExchangeRules.FormerMember;
        return new Acting(exchange, counterparty, actor, listing.Title, listing.Kind, refusal);
    }

    private Task<T> AtomicAsync<T>(Func<Task<T>> work) => db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
    {
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var result = await work();
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return result;
    });

    private ActivityEntry Alert(Guid ownerId, Guid exchangeId, string summary, bool seen) => new()
    {
        OwnerId = ownerId,
        Target = ActivityTarget.Exchange,
        TargetId = exchangeId,
        Summary = summary.Length <= 300 ? summary : summary[..300],
        At = Now,
        Seen = seen
    };
}
