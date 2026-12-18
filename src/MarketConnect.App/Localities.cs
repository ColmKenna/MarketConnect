using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MarketConnect.App;

// GeoNames IE populated places, county-qualified and reduced to ID, name and centre.
// https://download.geonames.org/export/dump/ (CC BY). Attribution in the shared layout.
public record Locality(int Id, string Name, double Latitude, double Longitude)
{
    public double Distance(Locality other)
    {
        const double rad = Math.PI / 180;
        var lat = Math.Sin((other.Latitude - Latitude) * rad / 2);
        var lon = Math.Sin((other.Longitude - Longitude) * rad / 2);
        return 12742 * Math.Asin(Math.Sqrt(lat * lat + Math.Cos(Latitude * rad)
            * Math.Cos(other.Latitude * rad) * lon * lon));
    }

    public string From(Locality origin) => Id == origin.Id ? "In your area"
        : $"About {Math.Max(1, Math.Round(Distance(origin)))} km away";
}

public static class Localities
{
    private static readonly Dictionary<int, Locality> Places;
    private static readonly Dictionary<string, Locality?> Lookup;
    private static readonly string[] SortedNames;

    static Localities()
    {
        Dictionary<int, Locality> places = [];
        Dictionary<string, Locality?> lookup = new(StringComparer.OrdinalIgnoreCase);
        List<string> names = [];

        foreach (var locality in Load())
        {
            places[locality.Id] = locality;
            names.Add(locality.Name);
            AddLookup(lookup, locality.Name, locality);
            var comma = locality.Name.IndexOf(',');
            if (comma > 0)
                AddLookup(lookup, locality.Name[..comma], locality);
        }

        var sortedNames = names.ToArray();
        Array.Sort(sortedNames, StringComparer.OrdinalIgnoreCase);

        Places = places;
        Lookup = lookup;
        SortedNames = sortedNames;
    }

    private static void AddLookup(Dictionary<string, Locality?> lookup, string key, Locality locality)
    {
        if (lookup.TryGetValue(key, out var existing))
        {
            if (existing != null && existing.Id != locality.Id)
                lookup[key] = null;
        }
        else
            lookup[key] = locality;
    }

    private static IEnumerable<Locality> Load()
    {
        using var stream = typeof(Localities).Assembly.GetManifestResourceStream("MarketConnect.App.Localities.tsv")!;
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line)
        {
            var fields = line.Split('\t');
            yield return new(int.Parse(fields[0], CultureInfo.InvariantCulture), fields[1],
                double.Parse(fields[2], CultureInfo.InvariantCulture), double.Parse(fields[3], CultureInfo.InvariantCulture));
        }
    }

    public static IEnumerable<Locality> All => Places.Values;
    public static Locality? Get(int? id) => Places.GetValueOrDefault(id ?? 0);

    public static Locality? Find(string? input)
    {
        var name = input?.Trim();
        if (string.IsNullOrEmpty(name)) return null;
        return Lookup.TryGetValue(name, out var match) ? match : null;
    }

    public static string[] Suggest(string? term, int limit = 30)
    {
        if (term is not { Length: >= 2 and <= 100 } || limit <= 0)
            return [];

        var index = Array.BinarySearch(SortedNames, term, StringComparer.OrdinalIgnoreCase);
        if (index < 0)
            index = ~index;
        else
            while (index > 0 && StringComparer.OrdinalIgnoreCase.Equals(SortedNames[index - 1], term))
                index--;

        var end = index;
        var max = Math.Min(SortedNames.Length, index + limit);
        while (end < max && SortedNames[end].StartsWith(term, StringComparison.OrdinalIgnoreCase))
            end++;

        return end == index ? [] : SortedNames[index..end];
    }
}

[AllowAnonymous]
public sealed class SuggestionsModel : PageModel
{
    public JsonResult OnGet(string? term) => new(Localities.Suggest(term));
}
