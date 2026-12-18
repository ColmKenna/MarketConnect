using MarketConnect.Data;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MarketConnect.App;

public static class ModelStateFieldErrors
{
    public static void AddFieldErrors(this ModelStateDictionary modelState,
        IEnumerable<FieldError> errors, string? prefix = null)
    {
        ArgumentNullException.ThrowIfNull(modelState);
        ArgumentNullException.ThrowIfNull(errors);

        HashSet<string> clearedKeys = new(StringComparer.Ordinal);
        foreach (var error in errors)
            AddFieldError(modelState, error.Field, error.Message, prefix, clearedKeys);
    }

    public static void AddFieldErrors(this ModelStateDictionary modelState,
        IEnumerable<ReviewFieldError> errors, string? prefix = null)
    {
        ArgumentNullException.ThrowIfNull(modelState);
        ArgumentNullException.ThrowIfNull(errors);

        HashSet<string> clearedKeys = new(StringComparer.Ordinal);
        foreach (var error in errors)
            AddFieldError(modelState, error.Field, error.Message, prefix, clearedKeys);
    }

    private static void AddFieldError(ModelStateDictionary modelState, string field, string message,
        string? prefix, HashSet<string> clearedKeys)
    {
        var normalizedPrefix = string.IsNullOrWhiteSpace(prefix) ? null : prefix.Trim().TrimEnd('.');
        var key = string.IsNullOrWhiteSpace(field)
            ? ""
            : normalizedPrefix == null
                ? field
                : $"{normalizedPrefix}.{field}";

        // Replace low-level binding errors (e.g. non-numeric score) with domain messages once per key,
        // while preserving attempted values and keeping multiple domain errors on the same field.
        if (key.Length > 0 && clearedKeys.Add(key) && modelState.TryGetValue(key, out var entry))
            entry.Errors.Clear();

        modelState.AddModelError(key, message);
    }
}
