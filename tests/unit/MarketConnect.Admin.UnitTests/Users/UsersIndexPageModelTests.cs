using System.Security.Claims;
using MarketConnect.Admin.Pages.Shared;
using MarketConnect.Admin.Tests.Infrastructure;
using MarketConnect.Admin.Pages.Admin.Users;
using MarketConnect.Admin.Services.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Moq;

namespace MarketConnect.Admin.Tests.Users;

/// <summary>
///     Unit tests for <see cref="IndexModel" /> handler logic, exercised directly
///     against a mocked <see cref="IUserListService" /> (no HTTP pipeline involved).
/// </summary>
public class UsersIndexPageModelTests
{
    private static Pagination DefaultPagination => Pagination.From(1, TestOptions.PageSize);

    private static ListResult<UserListItem> MakeResult(int pageNumber = 1, int pageSize = 10) => new()
    {
        Items = new[]
        {
            new UserListItem
            {
                Id = UserId.Create("u1"), UserName = "admin@sales.local", Email = "admin@sales.local",
                FullName = "Sys Admin", IsLockedOut = false, LockoutEnd = null
            }
        },
        TotalCount = 1,
        PageNumber = pageNumber,
        PageSize = pageSize
    };

    [Fact]
    public async Task OnGetAsync_NoQueryParameters_CallsServiceWithNullFilterAndFirstPage()
    {
        var mock = new Mock<IUserListService>();
        mock.Setup(s => s.GetUsersAsync(It.Is<ListQuery>(q => q.Filter == null && q.Pagination == DefaultPagination),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeResult());

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole);

        await model.OnGetAsync(CancellationToken.None);

        mock.Verify(
            s => s.GetUsersAsync(It.Is<ListQuery>(q => q.Filter == null && q.Pagination == DefaultPagination),
                It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OnGetAsync_FilterSpecified_PassesFilterToService()
    {
        var mock = new Mock<IUserListService>();
        mock.Setup(s => s.GetUsersAsync(It.Is<ListQuery>(q => q.Filter == "admin" && q.Pagination == DefaultPagination),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(MakeResult());

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole) { Filter = "admin" };

        await model.OnGetAsync(CancellationToken.None);

        mock.Verify(
            s => s.GetUsersAsync(It.Is<ListQuery>(q => q.Filter == "admin" && q.Pagination == DefaultPagination),
                It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OnGetAsync_ServiceReturnsResult_PopulatesUsersProperty()
    {
        ListResult<UserListItem> expected = MakeResult();
        var mock = new Mock<IUserListService>();
        mock.Setup(s => s.GetUsersAsync(It.IsAny<ListQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole);

        await model.OnGetAsync(CancellationToken.None);

        Assert.Same(expected, model.Users);
    }

    [Fact]
    public async Task OnPostUnlockAsync_ValidUserId_UnlocksUserAndRedirectsToPage()
    {
        var mock = new Mock<IUserListService>();
        mock.Setup(s => s.UnlockUserAsync(new UserActionContext(UserId.Create("u1"), null), It.IsAny<CancellationToken>()))
            .ReturnsAsync(UserUnlockResult.Succeeded);

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole)
        {
            TempData = TestTempData.Create()
        };

        IActionResult result = await model.OnPostUnlockAsync("u1", CancellationToken.None);

        RedirectToPageResult redirect = Assert.IsType<RedirectToPageResult>(result);
        Assert.NotNull(model.TempData.GetStatusMessage());
        Assert.Null(model.TempData.GetErrorMessage());
        mock.Verify(s => s.UnlockUserAsync(new UserActionContext(UserId.Create("u1"), null), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task OnPostUnlockAsync_InvalidUserId_ReturnsNotFound()
    {
        var mock = new Mock<IUserListService>();
        mock.Setup(s => s.UnlockUserAsync(new UserActionContext(UserId.Create("invalid"), null), It.IsAny<CancellationToken>()))
            .ReturnsAsync(UserUnlockResult.NotFound);

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole)
        {
            TempData = TestTempData.Create()
        };

        IActionResult result = await model.OnPostUnlockAsync("invalid", CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task OnPostUnlockAsync_IdentityOperationFails_ShowsOperatorErrorAndRedirects()
    {
        var mock = new Mock<IUserListService>();
        mock.Setup(s => s.UnlockUserAsync(new UserActionContext(UserId.Create("u1"), null), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserUnlockResult(
                UserUnlockStatus.Failed,
                new[] { "The lockout state could not be updated." }));

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole)
        {
            TempData = TestTempData.Create()
        };

        IActionResult result = await model.OnPostUnlockAsync("u1", CancellationToken.None);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Contains("could not be updated", model.TempData.GetErrorMessage());
        Assert.Null(model.TempData.GetStatusMessage());
    }

    [Fact]
    public async Task OnPostUnlockAsync_SelfActionBlocked_PassesActingUserAndShowsError()
    {
        var mock = new Mock<IUserListService>();
        mock.Setup(s => s.UnlockUserAsync(
                new UserActionContext(UserId.Create("admin"), UserId.Create("admin")),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(UserUnlockResult.SelfActionBlocked);

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, "admin") }, "test"))
        };
        var modelState = new ModelStateDictionary();
        var actionContext = new ActionContext(httpContext, new RouteData(), new PageActionDescriptor(), modelState);
        var model = new IndexModel(mock.Object, TestOptions.AdminConsole)
        {
            PageContext = new PageContext(actionContext)
            {
                ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), modelState)
            },
            TempData = TestTempData.Create(httpContext)
        };

        IActionResult result = await model.OnPostUnlockAsync("admin", CancellationToken.None);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal("You cannot unlock your own account.", model.TempData.GetErrorMessage());
        Assert.Null(model.TempData.GetStatusMessage());
        mock.Verify(s => s.UnlockUserAsync(
            new UserActionContext(UserId.Create("admin"), UserId.Create("admin")),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OnPostUnlockAsync_Success_PreservesFilterAndPageNumberInRedirect()
    {
        var mock = new Mock<IUserListService>();
        mock.Setup(s => s.UnlockUserAsync(new UserActionContext(UserId.Create("u1"), null), It.IsAny<CancellationToken>()))
            .ReturnsAsync(UserUnlockResult.Succeeded);

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole)
        {
            TempData = TestTempData.Create(),
            Filter = "sales",
            PageNumber = 3
        };

        IActionResult result = await model.OnPostUnlockAsync("u1", CancellationToken.None);

        RedirectToPageResult redirect = Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal("sales", redirect.RouteValues!["Filter"]);
        Assert.Equal(3, redirect.RouteValues["PageNumber"]);
    }

    [Fact]
    public async Task OnPostUnlockAsync_Failure_PreservesFilterAndPageNumberInRedirect()
    {
        var mock = new Mock<IUserListService>();
        mock.Setup(s => s.UnlockUserAsync(new UserActionContext(UserId.Create("u1"), null), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserUnlockResult(UserUnlockStatus.Failed, new[] { "Unlock failed." }));

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole)
        {
            TempData = TestTempData.Create(),
            Filter = "sales",
            PageNumber = 2
        };

        IActionResult result = await model.OnPostUnlockAsync("u1", CancellationToken.None);

        RedirectToPageResult redirect = Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal("sales", redirect.RouteValues!["Filter"]);
        Assert.Equal(2, redirect.RouteValues["PageNumber"]);
    }

    [Fact]
    public async Task OnPostUnlockAsync_PageNumberBelowOne_NormalizesToFirstPageInRedirect()
    {
        var mock = new Mock<IUserListService>();
        mock.Setup(s => s.UnlockUserAsync(new UserActionContext(UserId.Create("u1"), null), It.IsAny<CancellationToken>()))
            .ReturnsAsync(UserUnlockResult.Succeeded);

        var model = new IndexModel(mock.Object, TestOptions.AdminConsole)
        {
            TempData = TestTempData.Create(),
            Filter = "sales",
            PageNumber = 0
        };

        IActionResult result = await model.OnPostUnlockAsync("u1", CancellationToken.None);

        RedirectToPageResult redirect = Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal("sales", redirect.RouteValues!["Filter"]);
        Assert.Equal(1, redirect.RouteValues["PageNumber"]);
    }
}