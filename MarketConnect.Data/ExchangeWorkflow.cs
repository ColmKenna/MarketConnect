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
    public Guid SeekerId { get; init; }
    public string? SeekerName { get; init; }
    public Guid SharerId { get; init; }
    public string? SharerName { get; init; }
    public ExchangeState State { get; init; }
    public DateTimeOffset OpenedAt { get; init; }
    public DateTimeOffset? AgreedAt { get; init; }
    public DateTimeOffset? EndedAt { get; init; }
    public Guid Version { get; init; }
}

// A listing held by an active exchange. ExpectedBack is the agreed return-by date, when an item exchange has one.
public sealed record ListingHold(DateOnly? ExpectedBack);

public sealed class ExchangeWorkflow(MarketConnectDbContext db)
{
    // Lists show the most recent exchanges only. Paging arrives if real volumes need it.
    public const int ListLimit = 100;

    private IQueryable<ExchangeSummary> Summaries() =>
        from e in db.Exchanges.AsNoTracking()
        join l in db.Listings on e.ListingId equals l.Id
        from seeker in db.Profiles.Where(p => p.Id == e.SeekerId).DefaultIfEmpty()
        from sharer in db.Profiles.Where(p => p.Id == e.SharerId).DefaultIfEmpty()
        select new ExchangeSummary
        {
            Id = e.Id, RequestId = e.RequestId, ListingId = e.ListingId, ListingTitle = l.Title, Kind = l.Kind,
            SeekerId = e.SeekerId, SeekerName = seeker == null ? null : seeker.ProfileName,
            SharerId = e.SharerId, SharerName = sharer == null ? null : sharer.ProfileName,
            State = e.State, OpenedAt = e.OpenedAt, AgreedAt = e.AgreedAt, EndedAt = e.EndedAt, Version = e.Version
        };

    // Only the Seeker and the Sharer may see an exchange. Everyone else gets nothing.
    public Task<ExchangeSummary?> LoadForPartyAsync(Guid memberId, Guid exchangeId, CancellationToken ct = default) =>
        Summaries().Where(e => e.Id == exchangeId && (e.SeekerId == memberId || e.SharerId == memberId))
            .SingleOrDefaultAsync(ct);

    // Whether anyone may see that a listing is held, and when it's expected back. Reveals no party or other terms.
    public Task<ListingHold?> HoldAsync(Guid listingId, CancellationToken ct = default) =>
        (from e in db.Exchanges.AsNoTracking().Where(ExchangeRules.IsActive)
         where e.ListingId == listingId
         from agreed in db.TermsProposals.Where(p => p.Id == e.AgreedProposalId).DefaultIfEmpty()
         select new ListingHold(agreed == null ? null : agreed.ReturnBy))
        .SingleOrDefaultAsync(ct);

    // Active exchanges first, then the most recently opened.
    public Task<List<ExchangeSummary>> ListForMemberAsync(Guid memberId, CancellationToken ct = default) =>
        Summaries().Where(e => e.SeekerId == memberId || e.SharerId == memberId)
            .OrderBy(e => ExchangeRules.ActiveStates.Contains(e.State) ? 0 : 1)
            .ThenByDescending(e => e.OpenedAt).ThenBy(e => e.Id)
            .Take(ListLimit).ToListAsync(ct);
}
