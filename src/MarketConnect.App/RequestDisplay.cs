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

    // An open request past its expiry time reads as expired before the clock records it.
    public static string State(RequestState state, DateTimeOffset expiresAt, DateTimeOffset now) =>
        State(state == RequestState.Open && expiresAt <= now ? RequestState.Expired : state);

    // Rounded down, so the label never promises more time than is left.
    public static string ExpiresIn(DateTimeOffset expiresAt, DateTimeOffset now)
    {
        var hours = (int)Math.Floor((expiresAt - now).TotalHours);
        return hours < 1 ? "Expires in less than an hour" : $"Expires in {hours} hour{(hours == 1 ? "" : "s")}";
    }

    public static string IrishTime(DateTimeOffset at) =>
        TimeZoneInfo.ConvertTime(at, Ireland).ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture);

    public static string Date(DateOnly date) => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    public static string UntilLabel(OfferKind kind) => kind == OfferKind.Produce ? "Collect by" : "Return by";
}
