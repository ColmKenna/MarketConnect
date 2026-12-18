using System.Data;
using MarketConnect.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

public sealed record RequestInput(string? Purpose, DateOnly? From, DateOnly? Until, int WindowDays);

// Overdue: the Seeker holds an overdue loan, and may not request until it is returned or extended.
public enum SubmitOutcome { Created, Invalid, Unavailable, Changed, Ineligible, Duplicate, Overdue }

public sealed record SubmitResult(SubmitOutcome Outcome, Guid? RequestId, IReadOnlyList<string> Errors)
{
    public IReadOnlyList<FieldError> FieldErrors { get; init; } = [];

    public static SubmitResult Of(SubmitOutcome outcome, Guid? requestId = null) => new(outcome, requestId, []);

    public static SubmitResult Invalid(IReadOnlyList<FieldError> fieldErrors) =>
        new(SubmitOutcome.Invalid, null, fieldErrors.Select(e => e.Message).ToList()) { FieldErrors = fieldErrors };
}

// Init-only properties, not a positional record, so EF can filter and order on the projection.
public sealed record RequestSummary
{
    public Guid Id { get; init; }
    public Guid ListingId { get; init; }
    public required string ListingTitle { get; init; }
    public OfferKind Kind { get; init; }
    public Guid SeekerId { get; init; }
    public required string SeekerName { get; init; }
    public Guid SharerId { get; init; }
    public required string SharerName { get; init; }
    public required string Purpose { get; init; }
    public DateOnly From { get; init; }
    public DateOnly? Until { get; init; }
    public int WindowDays { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public RequestState State { get; init; }
    public Guid Version { get; init; }
    // Public trust signals and the residence used only for an approximate Member distance.
    public required Trust SeekerTrust { get; init; }
    public int? SeekerResidence { get; init; }
    // The exchange this request opened, once accepted.
    public Guid? ExchangeId { get; init; }
    // Whether another request's active exchange holds the listing, so this one can't be accepted yet.
    public bool HeldByAnother { get; init; }
}

// The result of an action on an existing request. NotFound covers anyone who may not take the action.
public enum RequestActionOutcome { Done, NotFound, Changed, Expired, NoLongerActive, TooEarly, Held }

// The result of an action on a request. ExchangeId is set only when an acceptance opened an exchange.
public sealed record RequestActionResult(RequestActionOutcome Outcome, Guid? ExchangeId = null);

public sealed record RequestLists(IReadOnlyList<RequestSummary> Received, IReadOnlyList<RequestSummary> Sent);

public sealed class RequestWorkflow(MarketConnectDbContext db, TimeProvider time)
{
    // Lists show the most recent requests only. Paging arrives if real volumes need it.
    public const int ListLimit = 100;
    // Requests handled per clock run, soonest expiry first. Anything left over is picked up a minute later.
    public const int SweepBatch = 200;

    public DateTimeOffset Now => time.GetUtcNow();

    private Task<T> AtomicAsync<T>(Func<Task<T>> work) => db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
    {
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var result = await work();
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return result;
    });

    private static ActivityEntry Alert(Guid ownerId, ActivityTarget target, Guid targetId, string summary,
        DateTimeOffset at, bool seen) => new()
    {
        OwnerId = ownerId,
        Target = target,
        TargetId = targetId,
        Summary = summary.Length <= 300 ? summary : summary[..300],
        At = at,
        Seen = seen
    };

    private void Notify(Guid ownerId, Guid requestId, string summary, bool seen) =>
        db.Add(Alert(ownerId, ActivityTarget.Request, requestId, summary, Now, seen));

    // Adds one alert per open request on the listing to the caller's context without saving, so the alerts commit
    // or roll back with the listing edit that caused them. Requests past their expiry time aren't alerted.
    public static async Task QueueChangeAlertsAsync(MarketConnectDbContext db, Guid listingId, string title,
        IReadOnlyCollection<string> fields, DateTimeOffset now, CancellationToken ct = default)
    {
        if (fields.Count == 0) return;
        var open = await db.ListingRequests.AsNoTracking()
            .Where(r => r.ListingId == listingId && r.State == RequestState.Open && r.ExpiresAt > now)
            .Select(r => new { r.Id, r.SeekerId }).ToListAsync(ct);
        foreach (var request in open)
            db.Add(Alert(request.SeekerId, ActivityTarget.Request, request.Id, $"“{title}” was updated: {string.Join(", ", fields)}", now, seen: false));
    }

    public static IReadOnlyList<string> Validate(RequestInput input, DateOnly today) =>
        ValidateFields(input, today).Select(e => e.Message).ToList();

    public static IReadOnlyList<FieldError> ValidateFields(RequestInput input, DateOnly today)
    {
        List<FieldError> errors = [];
        var purpose = input.Purpose?.Trim() ?? "";
        if (purpose.Length < RequestRules.PurposeMinLength)
            errors.Add(new(nameof(RequestInput.Purpose), $"Describe what you need it for in at least {RequestRules.PurposeMinLength} characters."));
        else if (purpose.Length > RequestRules.PurposeMaxLength)
            errors.Add(new(nameof(RequestInput.Purpose), $"Keep the purpose to {RequestRules.PurposeMaxLength} characters or fewer."));
        if (ContactDetails.AppearIn(purpose))
            errors.Add(new(nameof(RequestInput.Purpose), "Remove email addresses and telephone numbers. Contact details are shared after acceptance."));

        if (input.From is not { } from) errors.Add(new(nameof(RequestInput.From), "Choose a start date."));
        else if (from < today) errors.Add(new(nameof(RequestInput.From), "Choose today or a later start date."));
        else if (from > today.AddDays(RequestRules.LatestStartDays))
            errors.Add(new(nameof(RequestInput.From), $"Choose a start date within the next {RequestRules.LatestStartDays} days."));
        if (input.From is { } start && input.Until < start)
            errors.Add(new(nameof(RequestInput.Until), "The end date must be on or after the start date."));

        if (!RequestRules.WindowDays.Contains(input.WindowDays))
            errors.Add(new(nameof(RequestInput.WindowDays), $"Choose an expiry window of {string.Join(", ", RequestRules.WindowDays)} days."));
        return errors;
    }

    public async Task<SubmitResult> SubmitAsync(Guid seekerId, Guid listingId, Guid listingVersion,
        RequestInput input, CancellationToken ct = default)
    {
        var today = ListingVisibility.Today(time);
        var errors = ValidateFields(input, today);
        if (errors.Count > 0) return SubmitResult.Invalid(errors);

        try
        {
            return await AtomicAsync(async () =>
            {
                var seeker = await db.Profiles.AsNoTracking().Where(p => p.Id == seekerId)
                    .Select(p => new { p.ProfileName, p.Suspended }).SingleOrDefaultAsync(ct);
                if (seeker is null or { Suspended: true }) return SubmitResult.Of(SubmitOutcome.Ineligible);
                if (await db.Exchanges.Where(ExchangeRules.IsOverdue(today)).AnyAsync(e => e.SeekerId == seekerId, ct))
                    return SubmitResult.Of(SubmitOutcome.Overdue);

                // Hold the listing row so a pause, edit or removal lands either before this check or after the request.
                var listing = await db.Listings
                    .FromSql($"SELECT * FROM Listings WITH (UPDLOCK) WHERE Id = {listingId}")
                    .WhereRequestable(today, db.Exchanges)
                    .Select(x => new { x.OwnerId, x.Title, x.Version })
                    .SingleOrDefaultAsync(ct);
                if (listing == null) return SubmitResult.Of(SubmitOutcome.Unavailable);
                if (listing.OwnerId == seekerId) return SubmitResult.Of(SubmitOutcome.Ineligible);
                if (listing.Version != listingVersion) return SubmitResult.Of(SubmitOutcome.Changed);

                var existing = await OpenRequestIdAsync(seekerId, listingId, ct);
                if (existing != null) return SubmitResult.Of(SubmitOutcome.Duplicate, existing);

                var request = new ListingRequest
                {
                    ListingId = listingId,
                    SeekerId = seekerId,
                    SharerId = listing.OwnerId,
                    Purpose = input.Purpose!.Trim(),
                    From = input.From!.Value,
                    Until = input.Until,
                    WindowDays = input.WindowDays,
                    CreatedAt = Now,
                    ExpiresAt = Now.AddDays(input.WindowDays),
                    State = RequestState.Open,
                    ListingVersion = listing.Version
                };
                db.ListingRequests.Add(request);
                Notify(listing.OwnerId, request.Id, $"New request for “{listing.Title}” from {seeker.ProfileName}", seen: false);
                Notify(seekerId, request.Id, $"Request sent for “{listing.Title}”", seen: true);
                return SubmitResult.Of(SubmitOutcome.Created, request.Id);
            });
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // A concurrent submission won the one-open-request index.
            db.ChangeTracker.Clear();
            return SubmitResult.Of(SubmitOutcome.Duplicate, await OpenRequestIdAsync(seekerId, listingId, ct));
        }
    }

    private Task<Guid?> OpenRequestIdAsync(Guid seekerId, Guid listingId, CancellationToken ct) =>
        db.ListingRequests.AsNoTracking()
            .Where(r => r.SeekerId == seekerId && r.ListingId == listingId && r.State == RequestState.Open)
            .Select(r => (Guid?)r.Id).SingleOrDefaultAsync(ct);

    private IQueryable<RequestSummary> Summaries()
    {
        var active = db.Exchanges.Where(ExchangeRules.IsActive);
        return from r in db.ListingRequests.AsNoTracking()
            join l in db.Listings on r.ListingId equals l.Id
            join seeker in db.Profiles on r.SeekerId equals seeker.Id
            join sharer in db.Profiles on r.SharerId equals sharer.Id
            select new RequestSummary
            {
                Id = r.Id, ListingId = r.ListingId, ListingTitle = l.Title, Kind = l.Kind,
                SeekerId = r.SeekerId, SeekerName = seeker.ProfileName, SharerId = r.SharerId, SharerName = sharer.ProfileName,
                Purpose = r.Purpose, From = r.From, Until = r.Until, WindowDays = r.WindowDays,
                CreatedAt = r.CreatedAt, ExpiresAt = r.ExpiresAt, Version = r.Version,
                // Hide stale acceptance actions immediately, before the request sweep records closure.
                State = r.State == RequestState.Open && (l.CollectedAt != null || l.DeletedAt != null) ? RequestState.Closed : r.State,
                SeekerTrust = new Trust(seeker.IdentityApproved, seeker.AddressApproved, seeker.PreviousAddress),
                SeekerResidence = seeker.ResidentialLocalityId,
                ExchangeId = db.Exchanges.Where(e => e.RequestId == r.Id).Select(e => (Guid?)e.Id).FirstOrDefault(),
                HeldByAnother = active.Any(e => e.ListingId == r.ListingId && e.RequestId != r.Id)
            };
    }

    // An open request whose expiry time has passed counts as expired before the clock records it.
    private RequestActionOutcome? Resolved(ListingRequest request) => request.State switch
    {
        RequestState.Open when request.ExpiresAt <= Now => RequestActionOutcome.Expired,
        RequestState.Open => null,
        RequestState.Expired => RequestActionOutcome.Expired,
        _ => RequestActionOutcome.NoLongerActive
    };

    private Task<ListingRequest?> LockRequestAsync(Guid requestId, CancellationToken ct) =>
        db.ListingRequests.FromSql($"SELECT * FROM ListingRequests WITH (UPDLOCK) WHERE Id = {requestId}")
            .SingleOrDefaultAsync(ct);

    // Only the Sharer may decline, and only the version they reviewed. The listing is left as it is.
    public async Task<RequestActionOutcome> DeclineAsync(Guid sharerId, Guid requestId, Guid version,
        CancellationToken ct = default)
    {
        try
        {
            return await AtomicAsync(async () =>
            {
                var request = await LockRequestAsync(requestId, ct);
                if (request == null || request.SharerId != sharerId) return RequestActionOutcome.NotFound;
                if (Resolved(request) is { } resolved) return resolved;
                if (request.Version != version) return RequestActionOutcome.Changed;

                request.State = RequestState.Declined;
                request.ResolvedAt = Now;
                request.Version = Guid.NewGuid();
                var title = await db.Listings.Where(l => l.Id == request.ListingId).Select(l => l.Title).SingleAsync(ct);
                Notify(request.SeekerId, request.Id, $"Your request for “{title}” was declined", seen: false);
                return RequestActionOutcome.Done;
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return RequestActionOutcome.Changed;
        }
    }

    // Only the Sharer may accept, and only the version they reviewed. Accepting opens a Negotiating exchange that holds
    // the listing. The listing and request rows are locked, so a second acceptance on the same listing sees the hold.
    // The filtered unique index on active exchanges is the backstop for anything that gets past the lock.
    public async Task<RequestActionResult> AcceptAsync(Guid sharerId, Guid requestId, Guid version, CancellationToken ct = default)
    {
        try
        {
            return await AtomicAsync(async () =>
            {
                var request = await LockRequestAsync(requestId, ct);
                if (request == null || request.SharerId != sharerId) return new RequestActionResult(RequestActionOutcome.NotFound);
                if (Resolved(request) is { } resolved) return new RequestActionResult(resolved);
                if (request.Version != version) return new RequestActionResult(RequestActionOutcome.Changed);

                // A paused listing may still be accepted: the Sharer is answering a request made while it was available.
                var listing = await db.Listings
                    .FromSql($"SELECT * FROM Listings WITH (UPDLOCK) WHERE Id = {request.ListingId}")
                    .WhereCurrent(ListingVisibility.Today(time))
                    .SingleOrDefaultAsync(ct);
                var parties = await db.Profiles.AsNoTracking()
                    .Where(p => p.Id == request.SeekerId || p.Id == request.SharerId)
                    .Select(p => new { p.Id, p.ProfileName, p.Suspended }).ToListAsync(ct);
                if (listing == null || parties.Count != 2 || parties.Any(p => p.Suspended))
                    return new RequestActionResult(RequestActionOutcome.NoLongerActive);
                if (await db.Exchanges.Where(ExchangeRules.IsActive).AnyAsync(e => e.ListingId == request.ListingId, ct))
                    return new RequestActionResult(RequestActionOutcome.Held);

                // Invalidate any listing edit that passed its hold check before this transaction committed.
                listing.Version = Guid.NewGuid();
                request.State = RequestState.Accepted;
                request.ResolvedAt = Now;
                request.Version = Guid.NewGuid();
                var exchange = new Exchange
                {
                    RequestId = request.Id,
                    ListingId = request.ListingId,
                    ListingUnit = listing.Unit,
                    SeekerId = request.SeekerId,
                    SharerId = request.SharerId,
                    State = ExchangeState.Negotiating,
                    OpenedAt = Now
                };
                db.Exchanges.Add(exchange);
                var seekerName = parties.Single(p => p.Id == request.SeekerId).ProfileName;
                var sharerName = parties.Single(p => p.Id == request.SharerId).ProfileName;
                db.Add(Alert(request.SeekerId, ActivityTarget.Exchange, exchange.Id,
                    $"{sharerName} accepted your request for “{listing.Title}”", Now, seen: false));
                db.Add(Alert(request.SharerId, ActivityTarget.Exchange, exchange.Id,
                    $"You accepted {seekerName}’s request for “{listing.Title}”", Now, seen: true));
                return new RequestActionResult(RequestActionOutcome.Done, exchange.Id);
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return new RequestActionResult(RequestActionOutcome.Changed);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Another acceptance on the same listing committed first.
            db.ChangeTracker.Clear();
            return new RequestActionResult(RequestActionOutcome.Held);
        }
    }

    // Only the Seeker may keep a request open, and only in its last 24 hours. Each extension starts a new nudge cycle.
    public async Task<RequestActionOutcome> KeepOpenAsync(Guid seekerId, Guid requestId, Guid version,
        CancellationToken ct = default)
    {
        try
        {
            return await AtomicAsync(async () =>
            {
                var request = await LockRequestAsync(requestId, ct);
                if (request == null || request.SeekerId != seekerId) return RequestActionOutcome.NotFound;
                if (Resolved(request) is { } resolved) return resolved;
                if (!RequestRules.InKeepOpenWindow(request.ExpiresAt, Now)) return RequestActionOutcome.TooEarly;
                if (request.Version != version) return RequestActionOutcome.Changed;

                request.ExpiresAt += RequestRules.Extension;
                request.NudgedAt = null;
                request.Extensions++;
                request.Version = Guid.NewGuid();
                return RequestActionOutcome.Done;
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return RequestActionOutcome.Changed;
        }
    }

    // Run by the request clock. Each request is settled in its own transaction under a row lock, so overlapping
    // runs, a run retried after a failure and the suspension notifier act once. Closure comes first: a request whose
    // listing or party has gone away closes rather than expires. The nudge leaves the version alone: it changes
    // nothing a party is deciding about.
    public async Task SweepAsync(CancellationToken ct = default)
    {
        var now = Now;
        var nudgeBy = now + RequestRules.NudgeLead;
        var current = db.Listings.WhereCurrent(ListingVisibility.Today(time)).Select(l => l.Id);
        var due = await db.ListingRequests.AsNoTracking()
            .Where(r => r.State == RequestState.Open && (r.ExpiresAt <= now
                || (r.NudgedAt == null && r.ExpiresAt <= nudgeBy)
                || !current.Contains(r.ListingId)
                || db.Profiles.Any(p => p.Id == r.SeekerId && p.Suspended)))
            .OrderBy(r => r.ExpiresAt).Select(r => r.Id).Take(SweepBatch).ToListAsync(ct);
        foreach (var id in due)
            await AtomicAsync(async () =>
            {
                var request = await LockRequestAsync(id, ct);
                if (request is not { State: RequestState.Open }) return false;
                if (await TryCloseAsync(request, ct)) return true;
                var title = await TitleAsync(request, ct);
                if (request.ExpiresAt <= Now)
                {
                    request.State = RequestState.Expired;
                    request.ResolvedAt = Now;
                    request.Version = Guid.NewGuid();
                    Notify(request.SeekerId, request.Id, $"Your request for “{title}” expired without a response", seen: false);
                    return true;
                }
                if (request.NudgedAt != null || !RequestRules.InKeepOpenWindow(request.ExpiresAt, Now)) return false;
                request.NudgedAt = Now;
                Notify(request.SeekerId, request.Id, $"Your request for “{title}” expires within 24 hours. Keep it open?",
                    seen: false);
                return true;
            });
    }

    // Called after a suspension commits. Closes the Member's open requests as Seeker or Sharer straight away
    // rather than at the next sweep. Closure re-checks the real state, so it does nothing for a Member who isn't
    // suspended, and nothing twice.
    public async Task CloseForMemberAsync(Guid memberId, CancellationToken ct = default)
    {
        var ids = await db.ListingRequests.AsNoTracking()
            .Where(r => r.State == RequestState.Open && (r.SeekerId == memberId || r.SharerId == memberId))
            .Select(r => r.Id).ToListAsync(ct);
        foreach (var id in ids)
            await AtomicAsync(async () =>
                await LockRequestAsync(id, ct) is { State: RequestState.Open } request && await TryCloseAsync(request, ct));
    }

    private Task<string> TitleAsync(ListingRequest request, CancellationToken ct) =>
        db.Listings.Where(l => l.Id == request.ListingId).Select(l => l.Title).SingleAsync(ct);

    // Closes a locked open request whose listing is no longer requestable or whose party is suspended. Alerts go
    // only to a party who isn't suspended, and never say why. A paused listing keeps its requests.
    private async Task<bool> TryCloseAsync(ListingRequest request, CancellationToken ct)
    {
        var suspended = await db.Profiles.Where(p => (p.Id == request.SeekerId || p.Id == request.SharerId) && p.Suspended)
            .Select(p => p.Id).ToListAsync(ct);
        var seekerSuspended = suspended.Contains(request.SeekerId);
        var sharerSuspended = suspended.Contains(request.SharerId);
        RequestCloseCause cause;
        if (seekerSuspended) cause = RequestCloseCause.SeekerSuspended;
        else if (sharerSuspended) cause = RequestCloseCause.SharerSuspended;
        else if (!await db.Listings.WhereCurrent(ListingVisibility.Today(time)).AnyAsync(l => l.Id == request.ListingId, ct))
            cause = RequestCloseCause.ListingUnavailable;
        else return false;

        request.State = RequestState.Closed;
        request.CloseCause = cause;
        request.ResolvedAt = Now;
        request.Version = Guid.NewGuid();
        var title = await TitleAsync(request, ct);
        if (!seekerSuspended)
            Notify(request.SeekerId, request.Id, $"Your request for “{title}” is no longer active", seen: false);
        else if (!sharerSuspended)
            Notify(request.SharerId, request.Id, $"A request for “{title}” is no longer active", seen: false);
        return true;
    }

    // The Seeker's open requests in their last 24 hours, for the pinned Activity block. Driven by state, not Seen.
    public Task<List<RequestSummary>> ExpiringForSeekerAsync(Guid seekerId, CancellationToken ct = default)
    {
        var now = Now;
        var soon = now + RequestRules.NudgeLead;
        return Summaries()
            .Where(r => r.SeekerId == seekerId && r.State == RequestState.Open && r.ExpiresAt > now && r.ExpiresAt <= soon)
            .OrderBy(r => r.ExpiresAt).ThenBy(r => r.Id).ToListAsync(ct);
    }

    // Only the Seeker and the Sharer may see a request. Everyone else gets nothing.
    public Task<RequestSummary?> LoadForPartyAsync(Guid memberId, Guid requestId, CancellationToken ct = default) =>
        Summaries().Where(r => r.Id == requestId && (r.SeekerId == memberId || r.SharerId == memberId))
            .SingleOrDefaultAsync(ct);

    public async Task<RequestLists> ListForMemberAsync(Guid memberId, CancellationToken ct = default)
    {
        var rows = await Summaries().Where(r => r.SeekerId == memberId || r.SharerId == memberId)
            .OrderBy(r => r.State == RequestState.Open ? 0 : 1).ThenByDescending(r => r.CreatedAt).ThenBy(r => r.Id)
            .Take(ListLimit).ToListAsync(ct);
        return new RequestLists(rows.Where(r => r.SharerId == memberId).ToList(),
            rows.Where(r => r.SeekerId == memberId).ToList());
    }
}
