using System.Text.RegularExpressions;

namespace MarketConnect.Domain;

// Contact details are exchanged only after acceptance, so public listing text and request purposes reject them.
public static class ContactDetails
{
    private static readonly Regex Pattern = new(
        @"[^\s@]+@[^\s@]+\.[^\s@]+|(?:\d[\s().+\-]*){7}",
        RegexOptions.NonBacktracking | RegexOptions.CultureInvariant);

    public static bool AppearIn(string? text) => !string.IsNullOrEmpty(text) && Pattern.IsMatch(text);
}
