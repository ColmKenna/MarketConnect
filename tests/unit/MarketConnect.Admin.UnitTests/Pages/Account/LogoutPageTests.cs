using System.Security.Claims;
using Duende.IdentityServer.Events;
using Duende.IdentityServer.Models;
using Duende.IdentityServer.Services;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Pages.Account;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Moq;

namespace MarketConnect.Admin.Tests.Pages.Account;

public class LogoutPageTests
{
    [Fact]
    public async Task RememberedMemberSeesPromptAndSigningOutRevokesSecurityStamp()
    {
        var users = new Mock<UserManager<ApplicationUser>>(
            new Mock<IUserStore<ApplicationUser>>().Object, null!, null!, null!, null!, null!, null!, null!, null!);
        var signIn = new Mock<SignInManager<ApplicationUser>>(users.Object, new Mock<IHttpContextAccessor>().Object,
            new Mock<IUserClaimsPrincipalFactory<ApplicationUser>>().Object, null!, null!, null!, null!);
        var member = new ApplicationUser();
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", member.Id), new Claim("member_remember", "1")], "test"))
        };
        users.Setup(x => x.GetUserAsync(context.User)).ReturnsAsync(member);
        var page = new LogoutModel(signIn.Object, Mock.Of<IIdentityServerInteractionService>(), Mock.Of<IEventService>())
        {
            PageContext = new PageContext { HttpContext = context }
        };

        Assert.IsType<PageResult>(await page.OnGetAsync("logout"));
        Assert.True(page.ShowLogoutPrompt);
        Assert.IsType<PageResult>(await page.OnPostAsync());
        users.Verify(x => x.UpdateSecurityStampAsync(member), Times.Once);
        signIn.Verify(x => x.SignOutAsync(), Times.Once);
    }

    [Fact]
    public async Task OnPostAsync_WhenSignOutIFrameUrlExists_ReturnsPageResultWithIFrameUrl()
    {
        var mockSignInManager = new Mock<SignInManager<ApplicationUser>>(
            new Mock<UserManager<ApplicationUser>>(
                new Mock<IUserStore<ApplicationUser>>().Object, null!, null!, null!, null!, null!, null!, null!, null!).Object,
            new Mock<IHttpContextAccessor>().Object,
            new Mock<IUserClaimsPrincipalFactory<ApplicationUser>>().Object,
            null!, null!, null!, null!);

        var mockInteraction = new Mock<IIdentityServerInteractionService>();
        var mockEvents = new Mock<IEventService>();

        string logoutId = "logout-123";
        string expectedIFrameUrl = "https://client.local/signout-oidc";

        mockInteraction
            .Setup(i => i.GetLogoutContextAsync(logoutId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LogoutRequest(expectedIFrameUrl, (LogoutMessage?)null));

        var pageModel = new LogoutModel(mockSignInManager.Object, mockInteraction.Object, mockEvents.Object)
        {
            LogoutId = logoutId,
            PageContext = new PageContext { HttpContext = new DefaultHttpContext() }
        };

        IActionResult result = await pageModel.OnPostAsync();

        Assert.IsType<PageResult>(result);
        Assert.Equal(expectedIFrameUrl, pageModel.SignOutIFrameUrl);
        Assert.False(pageModel.ShowLogoutPrompt);
    }

    [Fact]
    public async Task OnPostAsync_WhenNoSignOutIFrameUrlAndPostLogoutRedirectUriExists_RedirectsToUri()
    {
        var mockSignInManager = new Mock<SignInManager<ApplicationUser>>(
            new Mock<UserManager<ApplicationUser>>(
                new Mock<IUserStore<ApplicationUser>>().Object, null!, null!, null!, null!, null!, null!, null!, null!).Object,
            new Mock<IHttpContextAccessor>().Object,
            new Mock<IUserClaimsPrincipalFactory<ApplicationUser>>().Object,
            null!, null!, null!, null!);

        var mockInteraction = new Mock<IIdentityServerInteractionService>();
        var mockEvents = new Mock<IEventService>();

        string logoutId = "logout-456";
        string redirectUri = "https://client.local/post-logout";

        mockInteraction
            .Setup(i => i.GetLogoutContextAsync(logoutId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LogoutRequest((string?)null!, new LogoutMessage { PostLogoutRedirectUri = redirectUri }));

        var pageModel = new LogoutModel(mockSignInManager.Object, mockInteraction.Object, mockEvents.Object)
        {
            LogoutId = logoutId,
            PageContext = new PageContext { HttpContext = new DefaultHttpContext() }
        };

        IActionResult result = await pageModel.OnPostAsync();

        RedirectResult redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal(redirectUri, redirect.Url);
    }

    [Fact]
    public async Task OnPostAsync_WhenNoIFrameAndNoRedirectUri_ReturnsPageResult()
    {
        var mockSignInManager = new Mock<SignInManager<ApplicationUser>>(
            new Mock<UserManager<ApplicationUser>>(
                new Mock<IUserStore<ApplicationUser>>().Object, null!, null!, null!, null!, null!, null!, null!, null!).Object,
            new Mock<IHttpContextAccessor>().Object,
            new Mock<IUserClaimsPrincipalFactory<ApplicationUser>>().Object,
            null!, null!, null!, null!);

        var mockInteraction = new Mock<IIdentityServerInteractionService>();
        var mockEvents = new Mock<IEventService>();

        string logoutId = "logout-789";

        mockInteraction
            .Setup(i => i.GetLogoutContextAsync(logoutId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LogoutRequest((string?)null!, (LogoutMessage?)null));

        var pageModel = new LogoutModel(mockSignInManager.Object, mockInteraction.Object, mockEvents.Object)
        {
            LogoutId = logoutId,
            PageContext = new PageContext { HttpContext = new DefaultHttpContext() }
        };

        IActionResult result = await pageModel.OnPostAsync();

        Assert.IsType<PageResult>(result);
        Assert.Null(pageModel.SignOutIFrameUrl);
        Assert.False(pageModel.ShowLogoutPrompt);
    }
}
