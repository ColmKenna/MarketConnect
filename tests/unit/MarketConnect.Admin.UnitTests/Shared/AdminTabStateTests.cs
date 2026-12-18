using MarketConnect.Admin.Pages.Shared;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MarketConnect.Admin.Tests.Shared;

public class AdminTabStateTests
{
    [Fact]
    public void ResolveErrorTabIndex_SecondaryTabKeyPresentWithoutErrors_ReturnsDefaultTab()
    {
        var modelState = new ModelStateDictionary();
        modelState.SetModelValue("Input.RedirectUris", "https://example.test", "https://example.test");
        modelState.AddModelError("Input.GrantTypes", "At least one grant type must be selected.");

        int activeTab = AdminTabState.ResolveErrorTabIndex(modelState, ["Input.RedirectUris", "Input.CorsOrigins"]);

        Assert.Equal(0, activeTab);
    }

    [Fact]
    public void ResolveErrorTabIndex_SecondaryTabKeyHasError_ReturnsSecondaryTab()
    {
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("Input.RedirectUris[0]", "Invalid redirect URI.");

        int activeTab = AdminTabState.ResolveErrorTabIndex(modelState, ["Input.RedirectUris", "Input.CorsOrigins"]);

        Assert.Equal(1, activeTab);
    }

    [Fact]
    public void ResolveErrorTabIndex_MatchesPrefixesCaseInsensitively()
    {
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("input.slidingrefreshtokenlifetime", "Sliding lifetime exceeds absolute lifetime.");

        int activeTab = AdminTabState.ResolveErrorTabIndex(modelState, ["Input.SlidingRefreshTokenLifetime"]);

        Assert.Equal(1, activeTab);
    }

    [Fact]
    public void ResolveErrorTabIndex_ModelLevelErrorOnly_ReturnsDefaultTab()
    {
        var modelState = new ModelStateDictionary();
        modelState.AddModelError(string.Empty, "At least one grant type must be selected.");

        int activeTab = AdminTabState.ResolveErrorTabIndex(modelState, ["Input.RedirectUris"]);

        Assert.Equal(0, activeTab);
    }

    [Theory]
    [InlineData(null, "overview")]
    [InlineData("", "overview")]
    [InlineData("   ", "overview")]
    [InlineData("ROLES", "roles")]
    [InlineData("  Claims  ", "claims")]
    [InlineData("unknown", "overview")]
    public void NormalizeTab_TrimsLowercasesAndFallsBackToDefault(string? requestedTab, string expectedTab)
    {
        string normalized = AdminTabState.NormalizeTab(
            requestedTab,
            ["overview", "roles", "claims", "access", "danger"],
            "overview");

        Assert.Equal(expectedTab, normalized);
    }
}
