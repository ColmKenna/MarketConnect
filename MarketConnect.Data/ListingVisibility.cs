using MarketConnect.Domain;

namespace MarketConnect.Data;

public static class ListingVisibility
{
    private static readonly TimeZoneInfo Ireland = TimeZoneInfo.FindSystemTimeZoneById("Europe/Dublin");

    // Spoil-by dates are Irish calendar dates, so "today" must be too.
    public static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Ireland).DateTime);

    // Listings Members can currently see. Paused listings stay in: they still show on the Sharer's profile.
    public static IQueryable<Listing> WhereCurrent(this IQueryable<Listing> listings, DateOnly today) =>
        listings.Where(x =>
            x.CollectedAt == null && x.DeletedAt == null &&
            (x.SpoilBy == null || x.SpoilBy >= today) &&
            x.ModerationStatus == ListingModerationStatus.None &&
            !x.SuspensionHidden && !x.Owner.Suspended);

    // Listings a Member can find and request: current, not paused by the Sharer and not held by an active exchange.
    // A hold isn't part of WhereCurrent, so requests already open on a held listing stay open.
    public static IQueryable<Listing> WhereRequestable(this IQueryable<Listing> listings, DateOnly today,
        IQueryable<Exchange> exchanges)
    {
        var held = exchanges.Where(ExchangeRules.IsActive).Select(e => e.ListingId);
        return listings.WhereCurrent(today).Where(x => !x.Paused && !held.Contains(x.Id));
    }

    // Listings search shows: the requestable ones, and items out on loan, which show when they are due back but can't
    // be requested. A hold before handover stays out of search.
    public static IQueryable<Listing> WhereSearchable(this IQueryable<Listing> listings, DateOnly today,
        IQueryable<Exchange> exchanges)
    {
        var heldBeforeHandover = exchanges.Where(ExchangeRules.IsActive).Where(e => e.State != ExchangeState.OnLoan)
            .Select(e => e.ListingId);
        return listings.WhereCurrent(today).Where(x => !x.Paused && !heldBeforeHandover.Contains(x.Id));
    }
}
