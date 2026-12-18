using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MarketConnect.Admin.Pages.Shared;

/// <summary>
///     Shared helpers for binding and redisplaying Razor Pages forms backed by prefixed
///     <c>[BindProperty]</c> input models.
/// </summary>
public static class ModelStateExtensions
{
    /// <summary>
    ///     Records a field validation error under the bound <c>{prefix}.{propertyName}</c> key so
    ///     <c>asp-validation-for</c> spans bind to it instead of drifting to an unprefixed property name.
    /// </summary>
    public static void AddPrefixedModelError(
        this ModelStateDictionary modelState,
        string prefix,
        string propertyName,
        string errorMessage)
    {
        ArgumentNullException.ThrowIfNull(modelState);
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        ArgumentNullException.ThrowIfNull(errorMessage);

        string key = MatchesPrefix(propertyName, prefix)
            ? propertyName
            : $"{prefix}.{propertyName}";

        modelState.AddModelError(key, errorMessage);
    }

    /// <summary>
    ///     Removes only <see cref="ModelStateDictionary" /> entries matching <paramref name="prefix" />
    ///     or <c>{prefix}.*</c> so intentionally reassigned model properties render persisted values on
    ///     redisplay without discarding unrelated entries.
    /// </summary>
    public static void ClearPrefix(this ModelStateDictionary modelState, string prefix)
    {
        ArgumentNullException.ThrowIfNull(modelState);
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);

        List<string> keysToRemove = modelState.Keys
            .Where(key => MatchesPrefix(key, prefix))
            .ToList();

        foreach (string key in keysToRemove)
            modelState.Remove(key);
    }

    /// <summary>
    ///     Returns <see langword="true" /> when no <see cref="ModelStateDictionary" /> entry matching
    ///     <paramref name="prefix" /> or <c>{prefix}.*</c> is invalid, allowing multi-form pages to
    ///     validate one bound form without false errors from unsubmitted sibling forms.
    /// </summary>
    public static bool IsPrefixValid(this ModelStateDictionary modelState, string prefix)
    {
        ArgumentNullException.ThrowIfNull(modelState);
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);

        foreach ((string key, ModelStateEntry entry) in modelState)
        {
            if (MatchesPrefix(key, prefix) &&
                (entry.ValidationState == ModelValidationState.Invalid || entry.Errors.Count > 0))
                return false;
        }

        return true;
    }

    private static bool MatchesPrefix(string key, string prefix) =>
        key.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
        (key.Length > prefix.Length &&
         key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
         key[prefix.Length] is '.' or '[');
}
