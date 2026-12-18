using MarketConnect.Admin.Pages.Shared;
using MarketConnect.Admin.Tests.Infrastructure;

namespace MarketConnect.Admin.Tests.Shared;

public class TempDataFeedbackTests
{
    [Fact]
    public void SetAndGet_UseCanonicalKeysOnly()
    {
        var tempData = TestTempData.Create();

        tempData.SetStatusMessage("Saved.");
        tempData.SetWarningMessage("Partial notification failure.");
        tempData.SetErrorMessage("Operation denied.");

        Assert.Equal("Saved.", tempData[TempDataFeedback.StatusMessageKey]);
        Assert.Equal("Partial notification failure.", tempData[TempDataFeedback.WarningMessageKey]);
        Assert.Equal("Operation denied.", tempData[TempDataFeedback.ErrorMessageKey]);

        Assert.Equal("Saved.", tempData.GetStatusMessage());
        Assert.Equal("Partial notification failure.", tempData.GetWarningMessage());
        Assert.Equal("Operation denied.", tempData.GetErrorMessage());
    }

    [Fact]
    public void SetNullOrWhitespace_ClearsKey()
    {
        var tempData = TestTempData.Create();
        tempData.SetStatusMessage("Initial");
        tempData.SetWarningMessage("Warn");
        tempData.SetErrorMessage("Err");

        tempData.SetStatusMessage("   ");
        tempData.SetWarningMessage(null);
        tempData.SetErrorMessage(string.Empty);

        Assert.Null(tempData.GetStatusMessage());
        Assert.Null(tempData.GetWarningMessage());
        Assert.Null(tempData.GetErrorMessage());
    }

    [Fact]
    public void ReadStatusBanners_ReadsTempDataAndAppliesOverrides()
    {
        var tempData = TestTempData.Create();
        tempData.SetStatusMessage("Updated.");
        tempData.SetWarningMessage("Heads up.");

        StatusBannersModel banners = tempData.ReadStatusBanners(errorMessage: "Inline validation error.");

        Assert.Equal("Updated.", banners.StatusMessage);
        Assert.Equal("Heads up.", banners.WarningMessage);
        Assert.Equal("Inline validation error.", banners.ErrorMessage);
    }

    [Fact]
    public void SecretRevealBannerModel_UsesDefaultTitleWhenOmittedOrBlank_AndCustomTitleWhenProvided()
    {
        var defaultModel = new SecretRevealBannerModel("secret-1", "client-a");
        var blankModel = new SecretRevealBannerModel("secret-1", "client-a", title: "   ");
        var customModel = new SecretRevealBannerModel("secret-1", title: "API Resource Secret Generated");

        Assert.Equal(SecretRevealBannerModel.DefaultTitle, defaultModel.Title);
        Assert.Equal(SecretRevealBannerModel.DefaultTitle, blankModel.Title);
        Assert.Equal("API Resource Secret Generated", customModel.Title);
    }
}
