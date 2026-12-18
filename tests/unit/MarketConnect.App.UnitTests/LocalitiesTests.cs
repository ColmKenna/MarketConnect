namespace MarketConnect.App.Tests;

public sealed class LocalitiesTests
{
    [Theory]
    [InlineData("Dublin, Dublin City", "Dublin, Dublin City")]
    [InlineData("Maynooth, Kildare", "Maynooth, Kildare")]
    [InlineData("Maynooth", "Maynooth, Kildare")]
    [InlineData("Celbridge", "Celbridge, Kildare")]
    [InlineData("maynooth", "Maynooth, Kildare")]
    [InlineData("  MAYNOOTH  ", "Maynooth, Kildare")]
    [InlineData("\t dublin, dublin city \n", "Dublin, Dublin City")]
    public void FindResolvesFullUniqueBareCaseInsensitiveAndWhitespacePaddedInputs(string input, string expectedName)
    {
        var match = Localities.Find(input);
        Assert.NotNull(match);
        Assert.Equal(expectedName, match.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Newtown")]
    [InlineData("newtown")]
    [InlineData("  Newtown  ")]
    [InlineData("not a real locality")]
    [InlineData("Maynooth, Cork")]
    public void FindReturnsNullForEmptyAmbiguousOrUnknownInputs(string? input) =>
        Assert.Null(Localities.Find(input));

    [Fact]
    public void FindMatchesLinearReferenceSemanticsAcrossAllEntries()
    {
        var all = Localities.All.ToArray();
        Assert.Equal(8276, all.Length);

        var bareCounts = all
            .GroupBy(x => x.Name.Split(',')[0], StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        foreach (var entry in all)
        {
            Assert.Equal(entry, Localities.Find(entry.Name));

            var bare = entry.Name.Split(',')[0];
            var expected = bareCounts[bare] == 1 ? entry : null;
            Assert.Equal(expected, Localities.Find(bare));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("M")]
    public void SuggestReturnsEmptyForNullEmptyOrSingleCharTerm(string? term) =>
        Assert.Empty(Localities.Suggest(term));

    [Fact]
    public void SuggestEnforcesUpperLengthBound()
    {
        var length100 = "Maynooth" + new string('x', 92);
        var length101 = "Maynooth" + new string('x', 93);
        Assert.Equal(100, length100.Length);
        Assert.Equal(101, length101.Length);

        Assert.Empty(Localities.Suggest(length100));
        Assert.Empty(Localities.Suggest(length101));
    }

    [Fact]
    public void SuggestMatchesTwoCharPrefixCaseInsensitivelyAndCapsAt30()
    {
        var lower = Localities.Suggest("ba");
        var upper = Localities.Suggest("BA");
        var mixed = Localities.Suggest("Ba");

        Assert.Equal(30, lower.Length);
        Assert.Equal(lower, upper);
        Assert.Equal(lower, mixed);
        Assert.All(lower, name => Assert.StartsWith("ba", name, StringComparison.OrdinalIgnoreCase));

        for (var i = 1; i < lower.Length; i++)
            Assert.True(StringComparer.OrdinalIgnoreCase.Compare(lower[i - 1], lower[i]) <= 0);
    }

    [Fact]
    public void SuggestHandlesExactNameZeroMatchesAndCustomLimit()
    {
        Assert.Contains("Maynooth, Kildare", Localities.Suggest("Maynooth, Kildare"));
        Assert.Empty(Localities.Suggest("Zzzzz"));
        Assert.Empty(Localities.Suggest("Ma", 0));
        Assert.Empty(Localities.Suggest("Ma", -5));
        Assert.Equal(5, Localities.Suggest("Ma", 5).Length);
    }

    [Fact]
    public void SuggestMatchesAllEntriesForPrefixInCaseInsensitiveOrder()
    {
        var expected = Localities.All
            .Select(x => x.Name)
            .Where(name => name.StartsWith("bar", StringComparison.OrdinalIgnoreCase))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .Take(30)
            .ToArray();

        var actual = Localities.Suggest("bar");
        Assert.Equal(expected, actual);
        Assert.Contains("BARNALYRA, Mayo County", actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("M")]
    [InlineData("Ma")]
    [InlineData("Mayno")]
    [InlineData("Zzzzz")]
    public void SuggestionsModelOnGetDelegatesToLocalitiesSuggest(string? term)
    {
        var model = new SuggestionsModel();
        var result = model.OnGet(term);
        var values = Assert.IsType<string[]>(result.Value);
        Assert.Equal(Localities.Suggest(term), values);
    }

    [Fact]
    public void SuggestionsModelOnGetEnforces100And101CharBounds()
    {
        var model = new SuggestionsModel();
        var exact100 = new string('a', 100);
        var over100 = new string('a', 101);

        Assert.Empty(Assert.IsType<string[]>(model.OnGet(exact100).Value));
        Assert.Empty(Assert.IsType<string[]>(model.OnGet(over100).Value));
    }
}
