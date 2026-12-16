using System.Data;
using MarketConnect.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

public sealed record RequestInput(string? Purpose, DateOnly? From, DateOnly? Until, int WindowDays);

public enum SubmitOutcome { Created, Invalid, Unavailable, Changed, Ineligible, Duplicate }

public sealed record SubmitResult(SubmitOutcome Outcome, Guid? RequestId, IReadOnlyList<string> Errors)
{
    public static SubmitResult Of(SubmitOutcome outcome, Guid? requestId = null) => new(outcome, requestId, []);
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
}

// The result of an action on an existing request. NotFound covers anyone who may not take the action.
public enum RequestActionOutcome { Done, NotFound, Changed, Expired, NoLongerActive, TooEarly }

public sealed record RequestLists(IReadOnlyList<RequestSummary> Received, IReadOnlyList<RequestSummary> Sent);

public sealed class RequestWorkflow(MarketConnectDbContext db, TimeProvider time)
{
    // Lists show the most recent requests only. Paging arrives if real volumes need it.
    public const int ListLimit = 100;
    // Requests handled per clock run, soonest expiry first. Anything left over is picked up a minute later.
    public const int SweepBatch = 200;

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

    private void Notify(Guid ownerId, Guid requestId, string summary, bool seen) =>
        db.Add(new ActivityEntry
        {
            OwnerId = ownerId,
            Target = ActivityTarget.Request,
            TargetId = requestId,
            Summary = summary.Length <= 300 ? summary : summary[..300],
            At = Now,
            Seen = seen
        });

    public static IReadOnlyList<string> Validate(RequestInput input, DateOnly today)
    {
        List<string> errors = [];
        var purpose = input.Purpose?.Trim() ?? "";
        if (purpose.Length < RequestRules.PurposeMinLength)
            errors.Add($"Describe what you need it for in at least {RequestRules.PurposeMinLength} characters.");
        else if (purpose.Length > RequestRules.PurposeMaxLength)
            errors.Add($"Keep the purpose to {RequestRules.PurposeMaxLength} characters or fewer.");
        if (ContactDetails.AppearIn(purpose))
            errors.Add("Remove email addresses and telephone numbers. Contact details are shared after acceptance.");

        if (input.From is not { } from) errors.Add("Choose a start date.");
        else if (from < today) errors.Add("Choose today or a later start date.");
        else if (from > today.AddDays(RequestRules.LatestStartDays))
            errors.Add($"Choose a start date within the next {RequestRules.LatestStartDays} days.");
        if (input.From is { } start && input.Until < start)
            errors.Add("The end date must be on or after the start date.");

        if (!RequestRules.WindowDays.Contains(input.WindowDays))
            errors.Add($"Choose an expiry window of {string.Join(", ", RequestRules.WindowDays)} days.");
        return errors;
    }

    public async Task<SubmitResult> SubmitAsync(Guid seekerId, Guid listingId, Guid listingVersion,
        RequestInput input, CancellationToken ct = default)
    {
        var today = ListingVisibility.Today(time);
        var errors = Validate(input, today);
        if (errors.Count > 0) return new SubmitResult(SubmitOutcome.Invalid, null, errors);

        try
        {
            return await Atomic(async () =>
            {
                var seeker = await db.Profiles.AsNoTracking().Where(p => p.Id == seekerId)
                    .Select(p => new { p.ProfileName, p.Suspended }).SingleOrDefaultAsync(ct);
                if (seeker is null or { Suspended: true }) return SubmitResult.Of(SubmitOutcome.Ineligible);

                // Hold the listing row so a pause, edit or removal lands either before this check or after the request.
                var listing = await db.Listings
                    .FromSql($"SELECT * FROM Listings WITH (UPDLOCK) WHERE Id = {listingId}")
                    .WhereCurrent(today).Where(x => !x.Paused)
                    .Select(x => new { x.OwnerId, x.Title, x.Version })
                    .SingleOrDefaultAsync(ct);
                if (listing == null) return SubmitResult.Of(SubmitOutcome.Unavailable);
                // M9 adds the overdue-loan block here (US-013 AC2).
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

    private IQueryable<RequestSummary> Summaries() =>
        from r in db.ListingRequests.AsNoTracking()
        join l in db.Listings on r.ListingId equals l.Id
        join seeker in db.Profiles on r.SeekerId equals seeker.Id
        join sharer in db.Profiles on r.SharerId equals sharer.Id
        select new RequestSummary
        {
            Id = r.Id, ListingId = r.ListingId, ListingTitle = l.Title, Kind = l.Kind,
            SeekerId = r.SeekerId, SeekerName = seeker.ProfileName, SharerId = r.SharerId, SharerName = sharer.ProfileName,
            Purpose = r.Purpose, From = r.From, Until = r.Until, WindowDays = r.WindowDays,
            CreatedAt = r.CreatedAt, ExpiresAt = r.ExpiresAt, State = r.State, Version = r.Version,
            SeekerTrust = new Trust(seeker.IdentityApproved, seeker.AddressApproved, seeker.PreviousAddress),
            SeekerResidence = seeker.ResidentialLocalityId
        };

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
            return await Atomic(async () =>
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

    // Only the Seeker may keep a request open, and only in its last 24 hours. Each extension starts a new nudge cycle.
    public async Task<RequestActionOutcome> KeepOpenAsync(Guid seekerId, Guid requestId, Guid version,
        CancellationToken ct = default)
    {
        try
        {
            return await Atomic(async () =>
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
    // runs and a run retried after a failure alert once. The nudge leaves the version alone: it changes nothing
    // a party is deciding about.
    public async Task SweepAsync(CancellationToken ct = default)
    {
        var now = Now;
        var nudgeBy = now + RequestRules.NudgeLead;
        var due = await db.ListingRequests.AsNoTracking()
            .Where(r => r.State == RequestState.Open && (r.ExpiresAt <= now || (r.NudgedAt == null && r.ExpiresAt <= nudgeBy)))
            .OrderBy(r => r.ExpiresAt).Select(r => r.Id).Take(SweepBatch).ToListAsync(ct);
        foreach (var id in due)
            await Atomic(async () =>
            {
                var request = await LockRequestAsync(id, ct);
                if (request is not { State: RequestState.Open }) return false;
                var title = await db.Listings.Where(l => l.Id == request.ListingId).Select(l => l.Title).SingleAsync(ct);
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
