using System.Net;
using AngleSharp;
using AngleSharp.Dom;
using MarketConnect.Admin.Services.Users;
using MarketConnect.Admin.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace MarketConnect.Admin.Tests.Shared;

public class AdminAccessibilityIntegrationTests : IDisposable
{
    private readonly List<IDisposable> _disposables = new();

    public void Dispose()
    {
        foreach (IDisposable disposable in _disposables) disposable.Dispose();
    }

    private HttpClient CreateClient(IUserListService userListService)
    {
        var baseFactory = new AdminWebFactory();
        _disposables.Add(baseFactory);

        WebApplicationFactory<Program> factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services => { services.AddSingleton(userListService); });
        });
        _disposables.Add(factory);

        return factory.CreateClient();
    }

    private static async Task<IDocument> GetDocumentAsync(HttpResponseMessage response)
    {
        string html = await response.Content.ReadAsStringAsync();
        IBrowsingContext context = BrowsingContext.New(AngleSharp.Configuration.Default);
        return await context.OpenAsync(req => req.Content(html));
    }

    private static UserListItem MakeUser(string userName) => new()
    {
        Id = UserId.Create($"user-id-{userName}"),
        UserName = userName,
        Email = $"{userName}@example.com",
        FullName = $"Full Name {userName}",
        IsLockedOut = false,
        LockoutEnd = null
    };

    [Fact]
    public async Task AdminPage_ExposesSkipLink_Landmarks_AriaCurrent_AndAccessiblePagination()
    {
        var page1 = new ListResult<UserListItem>
        {
            Items = new[] { MakeUser("alice"), MakeUser("bob") },
            TotalCount = 3,
            PageNumber = 1,
            PageSize = 2
        };

        var page2 = new ListResult<UserListItem>
        {
            Items = new[] { MakeUser("charlie") },
            TotalCount = 3,
            PageNumber = 2,
            PageSize = 2
        };

        var mock = new Mock<IUserListService>();
        mock.Setup(s => s.GetUsersAsync(It.Is<ListQuery>(q => q.Pagination.PageNumber == 1), It.IsAny<CancellationToken>()))
            .ReturnsAsync(page1);
        mock.Setup(s => s.GetUsersAsync(It.Is<ListQuery>(q => q.Pagination.PageNumber == 2), It.IsAny<CancellationToken>()))
            .ReturnsAsync(page2);

        HttpClient client = CreateClient(mock.Object);

        HttpResponseMessage response1 = await client.GetAsync("/Admin/Users?PageNumber=1");
        Assert.Equal(HttpStatusCode.OK, response1.StatusCode);
        IDocument doc1 = await GetDocumentAsync(response1);

        // Skip link is first focusable anchor and targets #main-content
        IElement? skipLink = doc1.QuerySelector("body a.skip-link");
        Assert.NotNull(skipLink);
        Assert.Equal("#main-content", skipLink!.GetAttribute("href"));
        Assert.Equal("Skip to main content", skipLink.TextContent.Trim());

        IElement? firstFocusable = doc1.QuerySelector("body a[href], body button, body input, body select, body textarea");
        Assert.Same(skipLink, firstFocusable);

        // Main landmark target
        IElement? main = doc1.QuerySelector("main#main-content");
        Assert.NotNull(main);
        Assert.Equal("-1", main!.GetAttribute("tabindex"));

        // Sidebar aria-current="page" only on active section
        IElement? usersLink = doc1.QuerySelector("nav[aria-label='Main'] a[data-tip='Users']");
        Assert.NotNull(usersLink);
        Assert.Equal("page", usersLink!.GetAttribute("aria-current"));

        IElement? clientsLink = doc1.QuerySelector("nav[aria-label='Main'] a[data-tip='Clients']");
        Assert.NotNull(clientsLink);
        Assert.Null(clientsLink!.GetAttribute("aria-current"));

        // Breadcrumbs: current item has aria-current="page" and separators have aria-hidden="true"
        IElement? currentCrumb = doc1.QuerySelector("nav[aria-label='Breadcrumb'] span.current");
        Assert.NotNull(currentCrumb);
        Assert.Equal("page", currentCrumb!.GetAttribute("aria-current"));

        IHtmlCollection<IElement> separators = doc1.QuerySelectorAll("nav[aria-label='Breadcrumb'] span.sep");
        Assert.NotEmpty(separators);
        Assert.All(separators, sep => Assert.Equal("true", sep.GetAttribute("aria-hidden")));

        // Pagination footer uses <nav aria-label="Pagination"> and accessible disabled link on page 1
        IElement? paginationNav = doc1.QuerySelector("nav.pagination-footer[aria-label='Pagination']");
        Assert.NotNull(paginationNav);

        IElement? prevPage1 = paginationNav!.QuerySelector("[data-pagination='previous']");
        Assert.NotNull(prevPage1);
        Assert.Equal("A", prevPage1!.TagName);
        Assert.Equal("link", prevPage1.GetAttribute("role"));
        Assert.Equal("true", prevPage1.GetAttribute("aria-disabled"));
        Assert.Equal("Previous page", prevPage1.GetAttribute("aria-label"));
        Assert.Null(prevPage1.GetAttribute("href"));

        IElement? nextPage1 = paginationNav.QuerySelector("[data-pagination='next']");
        Assert.NotNull(nextPage1);
        Assert.Equal("A", nextPage1!.TagName);
        Assert.NotNull(nextPage1.GetAttribute("href"));
        Assert.Null(nextPage1.GetAttribute("aria-disabled"));

        // Zero roleless <span> elements carry aria-disabled or aria-label
        Assert.Empty(doc1.QuerySelectorAll("span[aria-disabled], span[aria-label]"));

        // Page 2: Next control is disabled <a role="link" aria-disabled="true">
        HttpResponseMessage response2 = await client.GetAsync("/Admin/Users?PageNumber=2");
        Assert.Equal(HttpStatusCode.OK, response2.StatusCode);
        IDocument doc2 = await GetDocumentAsync(response2);

        IElement? nextPage2 = doc2.QuerySelector("nav.pagination-footer[aria-label='Pagination'] [data-pagination='next']");
        Assert.NotNull(nextPage2);
        Assert.Equal("A", nextPage2!.TagName);
        Assert.Equal("link", nextPage2.GetAttribute("role"));
        Assert.Equal("true", nextPage2.GetAttribute("aria-disabled"));
        Assert.Equal("Next page", nextPage2.GetAttribute("aria-label"));
        Assert.Null(nextPage2.GetAttribute("href"));
        Assert.Empty(doc2.QuerySelectorAll("span[aria-disabled], span[aria-label]"));
    }
}
