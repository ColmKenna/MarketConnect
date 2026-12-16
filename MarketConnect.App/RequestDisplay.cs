using System.Globalization;
using MarketConnect.Domain;

namespace MarketConnect.App;

// Request pages share one wording for states and one Irish-time format for expiry.
public static class RequestDisplay
{
    private static readonly TimeZoneInfo Ireland = TimeZoneInfo.FindSystemTimeZoneById("Europe/Dublin");

    public static string State(RequestState state) => state switch
    {
        RequestState.Open => "Open",
        RequestState.Declined => "Declined",
        RequestState.Expired => "Expired",
        RequestState.Closed => "No longer active",
        RequestState.Accepted => "Accepted",
        _ => state.ToString()
    };

    public static string IrishTime(DateTimeOffset at) =>
        TimeZoneInfo.ConvertTime(at, Ireland).ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture);

    public static string Date(DateOnly date) => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    public static string UntilLabel(OfferKind kind) => kind == OfferKind.Produce ? "Collect by" : "Return by";
}
