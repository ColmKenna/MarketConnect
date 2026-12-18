using MarketConnect.Admin.Pages.Shared;
using MarketConnect.Admin.Tests.Infrastructure;
using MarketConnect.Admin.Pages.Admin.ApiScopes;
using MarketConnect.Admin.Services.ApiScopes;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace MarketConnect.Admin.Tests.ApiScopes;

/// <summary>
///     Unit tests for <see cref="IndexModel" /> handler logic, exercised directly
///     against a mocked <see cref="IApiScopeListService" /> (no HTTP pipeline involved).
/// </summary>
public class ApiScopesIndexPageModelTests
{
    private static Pagination DefaultPagination => Pagination.From(1, TestOptions.PageSize);

    private static ListResult<ApiScopeListItem> MakeResult(int pageNumber = 1, int pageSize = 10) => new()
    {
        Items = new[]
        {
            new ApiScopeListItem
                { Name = "sales.read", DisplayName = "Read Sales Data", Enabled = true, ClientReferenceCount = 2 }
        },
        TotalCount = 1,
        PageNumber = pageNumber,
        PageSize = pageSize
    };

    [Fact]
    public async Task OnGetAsync_NoQueryParameters_CallsServiceWithNullFilterAndFirstPage()
    {
        var mock = new Mock<IApiScopeListService>();
        mock.Setup(s => s.GetApiScopesAsync(new ListQuery(null, DefaultPagination), It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeResult());

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole);

        await model.OnGetAsync(CancellationToken.None);

        mock.Verify(s => s.GetApiScopesAsync(new ListQuery(null, DefaultPagination), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task OnGetAsync_ServiceReturnsResult_PopulatesApiScopesProperty()
    {
        ListResult<ApiScopeListItem> expected = MakeResult();
        var mock = new Mock<IApiScopeListService>();
        mock.Setup(s => s.GetApiScopesAsync(It.IsAny<ListQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole);

        await model.OnGetAsync(CancellationToken.None);

        Assert.Same(expected, model.ApiScopes);
    }

    [Fact]
    public async Task OnGetAsync_FilterSet_PassesFilterToService()
    {
        var mock = new Mock<IApiScopeListService>();
        mock.Setup(s => s.GetApiScopesAsync(new ListQuery("sales", DefaultPagination), It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeResult());
        var model = new IndexModel(mock.Object, TestOptions.AdminConsole) { Filter = "sales" };

        await model.OnGetAsync(CancellationToken.None);

        mock.Verify(s => s.GetApiScopesAsync(new ListQuery("sales", DefaultPagination), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task OnGetAsync_PageNumberBelowOne_NormalizesToFirstPageBeforeCallingService()
    {
        var mock = new Mock<IApiScopeListService>();
        mock.Setup(s => s.GetApiScopesAsync(It.IsAny<ListQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeResult());

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole) { PageNumber = 0 };

        await model.OnGetAsync(CancellationToken.None);

        mock.Verify(s => s.GetApiScopesAsync(new ListQuery(null, DefaultPagination), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task OnPostDeleteAsync_ServiceReturnsDeleted_RedirectsToPageWithoutErrorMessage()
    {
        var mock = new Mock<IApiScopeListService>();
        mock.Setup(s => s.DeleteApiScopeAsync("sales.read", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiScopeDeleteResult.Deleted);

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole)
        {
            TempData = TestTempData.Create()
        };

        IActionResult result = await model.OnPostDeleteAsync("sales.read", CancellationToken.None);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Null(model.TempData.GetErrorMessage());
    }

    [Fact]
    public async Task OnPostDeleteAsync_ServiceReturnsBlocked_RedirectsWithErrorMessageAndDoesNotThrow()
    {
        var mock = new Mock<IApiScopeListService>();
        mock.Setup(s => s.DeleteApiScopeAsync("sales.read", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiScopeDeleteResult.Blocked);

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole)
        {
            TempData = TestTempData.Create()
        };

        IActionResult result = await model.OnPostDeleteAsync("sales.read", CancellationToken.None);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Contains("sales.read", model.TempData.GetErrorMessage());
    }

    [Fact]
    public async Task OnPostDeleteAsync_ServiceReturnsNotFound_ReturnsNotFoundResult()
    {
        var mock = new Mock<IApiScopeListService>();
        mock.Setup(s => s.DeleteApiScopeAsync("missing.scope", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiScopeDeleteResult.NotFound);

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole);

        IActionResult result = await model.OnPostDeleteAsync("missing.scope", CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task OnPostDeleteAsync_NameIsWhitespace_ReturnsNotFoundWithoutCallingService()
    {
        var mock = new Mock<IApiScopeListService>();
        var model = new IndexModel(mock.Object, TestOptions.AdminConsole);

        IActionResult result = await model.OnPostDeleteAsync("   ", CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
        mock.Verify(s => s.DeleteApiScopeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OnPostDeleteAsync_LastItemOnPageTwo_ClampsPageNumberToTotalPages()
    {
        var page2 = Pagination.From(2, TestOptions.PageSize);
        var mock = new Mock<IApiScopeListService>();
        mock.Setup(s => s.DeleteApiScopeAsync("sales.read", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiScopeDeleteResult.Deleted);
        mock.Setup(s => s.GetApiScopesAsync(new ListQuery("sales", page2), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ListResult<ApiScopeListItem>
            {
                Items = Array.Empty<ApiScopeListItem>(),
                TotalCount = 10,
                PageNumber = 2,
                PageSize = 10
            });

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole)
        {
            Filter = "sales",
            PageNumber = 2
        };

        IActionResult result = await model.OnPostDeleteAsync("sales.read", CancellationToken.None);

        RedirectToPageResult redirect = Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal("sales", redirect.RouteValues!["Filter"]);
        Assert.Equal(1, redirect.RouteValues["PageNumber"]);
    }

    [Fact]
    public async Task OnPostDeleteAsync_ItemsRemainOnPageTwo_KeepsPageNumber()
    {
        var page2 = Pagination.From(2, TestOptions.PageSize);
        var mock = new Mock<IApiScopeListService>();
        mock.Setup(s => s.DeleteApiScopeAsync("sales.read", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiScopeDeleteResult.Deleted);
        mock.Setup(s => s.GetApiScopesAsync(new ListQuery("sales", page2), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ListResult<ApiScopeListItem>
            {
                Items = MakeResult(2).Items,
                TotalCount = 11,
                PageNumber = 2,
                PageSize = 10
            });

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole)
        {
            Filter = "sales",
            PageNumber = 2
        };

        IActionResult result = await model.OnPostDeleteAsync("sales.read", CancellationToken.None);

        RedirectToPageResult redirect = Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal("sales", redirect.RouteValues!["Filter"]);
        Assert.Equal(2, redirect.RouteValues["PageNumber"]);
    }

    [Fact]
    public async Task OnPostDeleteAsync_BlockedOnPageTwo_PreservesPageNumberWithoutRequerying()
    {
        var mock = new Mock<IApiScopeListService>();
        mock.Setup(s => s.DeleteApiScopeAsync("sales.read", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiScopeDeleteResult.Blocked);

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole)
        {
            TempData = TestTempData.Create(),
            Filter = "sales",
            PageNumber = 2
        };

        IActionResult result = await model.OnPostDeleteAsync("sales.read", CancellationToken.None);

        RedirectToPageResult redirect = Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal("sales", redirect.RouteValues!["Filter"]);
        Assert.Equal(2, redirect.RouteValues["PageNumber"]);
        mock.Verify(s => s.GetApiScopesAsync(It.IsAny<ListQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OnPostDeleteAsync_PageNumberBelowOne_NormalizesToFirstPage()
    {
        var mock = new Mock<IApiScopeListService>();
        mock.Setup(s => s.DeleteApiScopeAsync("sales.read", It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiScopeDeleteResult.Deleted);

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole)
        {
            Filter = "sales",
            PageNumber = -3
        };

        IActionResult result = await model.OnPostDeleteAsync("sales.read", CancellationToken.None);

        RedirectToPageResult redirect = Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal("sales", redirect.RouteValues!["Filter"]);
        Assert.Equal(1, redirect.RouteValues["PageNumber"]);
        mock.Verify(s => s.GetApiScopesAsync(It.IsAny<ListQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}