namespace MarketConnect.Admin.Pages.Shared;

/// <summary>
///     Formats accessible names for repeated row and item actions so each control starts
///     with its visible label (WCAG 2.2 SC 2.5.3) followed by concise item context.
/// </summary>
public static class ActionLabels
{
    public static string For(string visibleLabel, string? itemContext)
    {
        var label = visibleLabel.Trim();
        var context = itemContext?.Trim();
        return string.IsNullOrEmpty(context) ? label : $"{label} {context}";
    }
}
