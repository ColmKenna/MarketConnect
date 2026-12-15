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
    private static readonly Dictionary<int, Locality> Places = Load().ToDictionary(x => x.Id);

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
        var matches = All.Where(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
            || x.Name.Split(',')[0].Equals(name, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }
}

[AllowAnonymous]
public sealed class SuggestionsModel : PageModel
{
    public JsonResult OnGet(string? term) => new(Localities.All
        .Where(x => term is { Length: >= 2 and <= 100 } && x.Name.StartsWith(term, StringComparison.OrdinalIgnoreCase))
        .Take(30).Select(x => x.Name));
}
