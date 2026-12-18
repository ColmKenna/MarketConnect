using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MarketConnect.Admin.Pages.Shared;

/// <summary>
///     Shared helpers for resolving active tab state across tabbed admin Razor Pages.
/// </summary>
public static class AdminTabState
{
    /// <summary>
    ///     Returns <paramref name="secondaryTabIndex" /> when <paramref name="modelState" /> contains at least one
    ///     entry with validation errors whose key starts with any prefix in <paramref name="secondaryTabKeyPrefixes" />;
    ///     otherwise returns <paramref name="defaultTabIndex" />.
    /// </summary>
    public static int ResolveErrorTabIndex(
        ModelStateDictionary modelState,
        IReadOnlyList<string> secondaryTabKeyPrefixes,
        int defaultTabIndex = 0,
        int secondaryTabIndex = 1)
    {
        ArgumentNullException.ThrowIfNull(modelState);

        if (secondaryTabKeyPrefixes is null || secondaryTabKeyPrefixes.Count == 0)
            return defaultTabIndex;

        foreach ((string key, ModelStateEntry? entry) in modelState)
        {
            if (entry is not { Errors.Count: > 0 })
                continue;

            for (int i = 0; i < secondaryTabKeyPrefixes.Count; i++)
            {
                string prefix = secondaryTabKeyPrefixes[i];
                if (!string.IsNullOrWhiteSpace(prefix) &&
                    key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return secondaryTabIndex;
            }
        }

        return defaultTabIndex;
    }

    /// <summary>
    ///     Trims and lowercases <paramref name="tab" />, returning it if it is in <paramref name="allowedTabs" />;
    ///     otherwise returns <paramref name="defaultTab" />.
    /// </summary>
    public static string NormalizeTab(
        string? tab,
        IReadOnlyCollection<string> allowedTabs,
        string defaultTab)
    {
        ArgumentNullException.ThrowIfNull(allowedTabs);
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultTab);

        if (string.IsNullOrWhiteSpace(tab))
            return defaultTab;

        string normalized = tab.Trim().ToLowerInvariant();
        foreach (string allowedTab in allowedTabs)
        {
            if (string.Equals(allowedTab, normalized, StringComparison.OrdinalIgnoreCase))
                return normalized;
        }

        return defaultTab;
    }
}
