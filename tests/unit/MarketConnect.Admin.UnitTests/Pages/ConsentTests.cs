using System.Security.Claims;
using Duende.IdentityServer.Events;
using Duende.IdentityServer.Models;
using Duende.IdentityServer.Services;
using Duende.IdentityServer.Validation;
using MarketConnect.Admin.Pages.Consent;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Moq;

namespace MarketConnect.Admin.Tests.Pages;

public sealed class ConsentTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConsentShowsRequestedScopesAndRecordsDecision(bool grant)
    {
        const string url = "/connect/authorize/callback";
        var interaction = new Mock<IIdentityServerInteractionService>();
        var events = new Mock<IEventService>();
        var request = new AuthorizationRequest
        {
            Client = new Client { ClientId = "client" },
            ValidatedResources = new ResourceValidationResult
            {
                Resources = new Resources { ApiScopes = [new ApiScope("read")] },
                ParsedScopes = [new ParsedScopeValue("read")]
            }
        };
        interaction.Setup(x => x.GetAuthorizationContextAsync(url, It.IsAny<CancellationToken>())).ReturnsAsync(request);
        var page = new IndexModel(interaction.Object, events.Object)
        {
            PageContext = new PageContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "member")], "test"))
                }
            }
        };
        Assert.IsType<PageResult>(await page.OnGetAsync(url));
        Assert.Equal("client", page.ClientName);
        Assert.Equal("read", Assert.Single(page.ScopesRequested).Value);
        Assert.Equal(url, Assert.IsType<RedirectResult>(await page.OnPostAsync(url, grant)).Url);
        interaction.Verify(x => x.GrantConsentAsync(request, It.Is<ConsentResponse>(r => grant
            ? r.RememberConsent && r.ScopesValuesConsented!.Single() == "read"
            : r.Error == InteractionError.AccessDenied), It.IsAny<CancellationToken>()), Times.Once);
        events.Verify(x => x.RaiseAsync(It.Is<Event>(e => grant ? e is ConsentGrantedEvent : e is ConsentDeniedEvent),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
