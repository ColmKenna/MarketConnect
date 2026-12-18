using Microsoft.AspNetCore.Identity;

namespace MarketConnect.Admin.Data.Adapters;

/// <summary>
///     Formats <see cref="IdentityResult" /> error descriptions into a single space-delimited message.
/// </summary>
internal static class IdentityResultFormatting
{
    public static string FormatErrors(IdentityResult result) =>
        string.Join(" ", result.Errors.Select(e => e.Description));
}
