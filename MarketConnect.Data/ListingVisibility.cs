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
            (x.SpoilBy == null || x.SpoilBy >= today) &&
            x.ModerationStatus == ListingModerationStatus.None &&
            !x.SuspensionHidden && !x.Owner.Suspended);
}
