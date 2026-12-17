using System.Globalization;

namespace MarketConnect.Admin.Services.Clients;

// The list and details screens map the known grant types differently but share this fallback for any other.
internal static class GrantTypeLabel
{
    public static string Prettify(string grantType)
    {
        string[] words = grantType.Replace('_', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(" ", words.Select(w => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(w)));
    }
}
