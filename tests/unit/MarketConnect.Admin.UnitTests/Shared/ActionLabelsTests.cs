using MarketConnect.Admin.Pages.Shared;

namespace MarketConnect.Admin.Tests.Shared;

public class ActionLabelsTests
{
    [Theory]
    [InlineData("Manage", "client web-app", "Manage client web-app")]
    [InlineData("Revoke", "secret Primary key", "Revoke secret Primary key")]
    [InlineData("Delete", "API scope billing.read", "Delete API scope billing.read")]
    [InlineData("Remove", "role SysAdmin", "Remove role SysAdmin")]
    [InlineData("  Manage  ", "  user alice  ", "Manage user alice")]
    public void For_StartsWithVisibleLabelAndIncludesContext(string visibleLabel, string itemContext, string expected)
    {
        var result = ActionLabels.For(visibleLabel, itemContext);

        Assert.Equal(expected, result);
        Assert.StartsWith(visibleLabel.Trim(), result, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Delete", null, "Delete")]
    [InlineData("Delete", "", "Delete")]
    [InlineData("Delete", "   ", "Delete")]
    public void For_WithBlankContext_ReturnsTrimmedVisibleLabel(string visibleLabel, string? itemContext, string expected)
    {
        Assert.Equal(expected, ActionLabels.For(visibleLabel, itemContext));
    }
}
