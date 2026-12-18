using MarketConnect.App;

namespace MarketConnect.App.UnitTests;

public class ActionLabelsTests
{
    [Theory]
    [InlineData("Edit", "Sourdough starter", "Edit Sourdough starter")]
    [InlineData("Delete listing", "Sourdough starter", "Delete listing Sourdough starter")]
    [InlineData("Keep open", "request for Hand mixer", "Keep open request for Hand mixer")]
    [InlineData("Dismiss", "default search locality prompt", "Dismiss default search locality prompt")]
    [InlineData("  Return  ", "  to Discover  ", "Return to Discover")]
    public void For_StartsWithVisibleLabelAndIncludesContext(string visibleLabel, string itemContext, string expected)
    {
        var result = ActionLabels.For(visibleLabel, itemContext);

        Assert.Equal(expected, result);
        Assert.StartsWith(visibleLabel.Trim(), result, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Dismiss", null, "Dismiss")]
    [InlineData("Dismiss", "", "Dismiss")]
    [InlineData("Dismiss", "   ", "Dismiss")]
    public void For_WithBlankContext_ReturnsTrimmedVisibleLabel(string visibleLabel, string? itemContext, string expected)
    {
        Assert.Equal(expected, ActionLabels.For(visibleLabel, itemContext));
    }
}
