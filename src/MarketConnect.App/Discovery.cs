using System.Text.Json;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App;

public sealed record OfferView(Listing Offer, DateOnly Today, Locality? Origin,
    SharingProfile? Viewer, bool Detail = false, bool Preview = false)
{
    public bool Held { get; init; }
    // The due date when the hold is a loan. Nothing else about the loan or the borrower is shown.
    public DateOnly? OnLoanUntil { get; init; }
    public ReputationSummary? Reputation { get; init; }
    public int HeadingLevel { get; init; } = 2;
}

// The public trust signals one Member sees about another. Signed-out viewers see the profile name only.
// ExplainMissingDistance says "Distance unavailable" instead of leaving distance out when a residence is missing.
public sealed record MemberSummaryView(Guid Id, string ProfileName, Trust Trust, Locality? MemberHome,
    Locality? ViewerHome, bool SignedIn, bool ExplainMissingDistance = false)
{
    public ReputationSummary? Reputation { get; init; }
}

public sealed class Discovery(MarketConnectDbContext db, TimeProvider clock)
{
    public DateOnly Today => ListingVisibility.Today(clock);

    public IQueryable<Listing> Current => db.Listings.AsNoTracking().WhereCurrent(Today);

    // What Members can request. A paused or held listing stays out of request forms.
    public IQueryable<Listing> Requestable => db.Listings.AsNoTracking().WhereRequestable(Today, db.Exchanges);

    // What Members can find: the requestable listings and items out on loan.
    public IQueryable<Listing> Searchable => db.Listings.AsNoTracking().WhereSearchable(Today, db.Exchanges);

    public async Task<Locality?> ProfileLocationAsync(Guid id, CancellationToken ct) =>
        Localities.Get(await db.Profiles.Where(p => p.Id == id).Select(p => p.ResidentialLocalityId).SingleOrDefaultAsync(ct));

    public Task<List<Listing>> ProfileOffersAsync(Guid id, CancellationToken ct) =>
        Summaries(Current.Where(x => x.OwnerId == id).OrderBy(x => x.Paused).ThenBy(x => x.Title)).ToListAsync(ct);

    // The owner's listings held by an active exchange, with the due date when the hold is a loan.
    public Task<Dictionary<Guid, DateOnly?>> HoldsAsync(Guid ownerId, CancellationToken ct) =>
        db.Exchanges.AsNoTracking().Where(ExchangeRules.IsActive).Where(e => e.SharerId == ownerId)
            .Select(e => new { e.ListingId, Due = e.State == ExchangeState.OnLoan ? e.DueOn : null })
            .ToDictionaryAsync(x => x.ListingId, x => x.Due, ct);

    // Due dates of the listings among these that are out on loan.
    public Task<Dictionary<Guid, DateOnly>> LoanDueDatesAsync(IReadOnlyCollection<Guid> listingIds, CancellationToken ct) =>
        db.Exchanges.AsNoTracking().Where(e => e.State == ExchangeState.OnLoan && listingIds.Contains(e.ListingId))
            .Select(e => new { e.ListingId, e.DueOn }).ToDictionaryAsync(x => x.ListingId, x => x.DueOn!.Value, ct);

    // Keep image bytes and private account data out of list queries.
    public static IQueryable<Listing> Summaries(IQueryable<Listing> query) =>
        query.Select(x => new Listing
        {
            Id = x.Id, OwnerId = x.OwnerId, Kind = x.Kind, Title = x.Title, Description = x.Description,
            PickupId = x.PickupId, SpoilBy = x.SpoilBy, Quantity = x.Quantity, Unit = x.Unit,
            CollectedAt = x.CollectedAt, DeletedAt = x.DeletedAt,
            Paused = x.Paused, ModerationStatus = x.ModerationStatus, ModerationReason = x.ModerationReason,
            SuspensionHidden = x.SuspensionHidden, Version = x.Version,
            Owner = new SharingProfile
            {
                Id = x.OwnerId, ProfileName = x.Owner.ProfileName, IsVerified = x.Owner.IsVerified,
                ResidentialLocalityId = x.Owner.ResidentialLocalityId,
                IdentityApproved = x.Owner.IdentityApproved, AddressApproved = x.Owner.AddressApproved,
                PreviousAddress = x.Owner.PreviousAddress, Subject = "", Issuer = ""
            },
            Photos = x.Photos.OrderBy(p => p.Position).Select(p => new ListingPhoto
                { Id = p.Id, Jpeg = Array.Empty<byte>() }).ToList()
        });

    public async Task<List<Listing>> SearchAsync(Locality origin, int radius, OfferKind? kind, string? keyword,
        int skip, CancellationToken ct, bool availableNow = false)
    {
        // The OPENJSON rank rows have no EF key. Page their IDs first so photo collections
        // are correlated only against keyed listings, rechecking visibility before rendering.
        var page = await Nearby(origin, radius, kind, keyword, availableNow).Skip(skip).Take(21)
            .Select(x => new { x.Id, x.Version }).ToListAsync(ct);
        if (page.Count == 0) return [];
        var ids = page.Select(x => x.Id).ToArray();
        var rows = await Summaries((availableNow ? Requestable : Searchable).Where(x => ids.Contains(x.Id))).ToListAsync(ct);
        return page.Join(rows, key => key, x => new { x.Id, x.Version }, (_, offer) => offer).ToList();
    }

    public IQueryable<Listing> Nearby(Locality origin, int radius, OfferKind? kind, string? keyword,
        bool availableNow = false)
    {
        var matches = availableNow ? Requestable : Searchable;
        if (kind != null) matches = matches.Where(x => x.Kind == kind);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var term = keyword.Trim();
            matches = matches.Where(x => x.Title.Contains(term) || x.Description.Contains(term));
        }

        // Send one ordered set of locality keys. SQL filters and pages before loading offers.
        var keys = JsonSerializer.Serialize(Localities.All.Select(x => new { x.Id, Km = x.Distance(origin) })
            .Where(x => x.Km <= radius).OrderBy(x => x.Km).Select(x => x.Id));
        var nearby = db.Database.SqlQuery<LocalityRank>(
            $"SELECT CAST([value] AS int) AS Id, CAST([key] AS int) AS Ordinal FROM OPENJSON({keys})");
        return from listing in matches
               join place in nearby on listing.PickupId equals place.Id
               orderby place.Ordinal, listing.Id
               select listing;
    }
}

public sealed record LocalityRank(int Id, int Ordinal);
