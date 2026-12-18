using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using MarketConnect.Admin.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MarketConnect.Admin.Tests.Account;

// A Visitor who reaches the identity host from the member app's join prompt can always go back to browsing there.
[Trait("Story", "US-0061")]
public sealed class BackToBrowsingLinkTests(AdminWebFactory factory) : IClassFixture<AdminWebFactory>
{
    [Theory, Trait("AC", "AC-2")]
    [InlineData("/Account/MemberLogin", "https://member.test/", "true")]
    [InlineData("/Account/MemberLogin", "https://member.test", "false")]
    [InlineData("/Account/Register", "https://member.test/", "true")]
    [InlineData("/Account/Register", "https://member.test", "false")]
    public async Task ShowsBackToBrowsingLink(string path, string memberUri, string registration)
    {
        using WebApplicationFactory<Program> host = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Clients:MemberUri", memberUri);
            builder.UseSetting("Registration:Enabled", registration);
        });
        using HttpClient client = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Add("X-Test-Auth", "anonymous");

        using HttpResponseMessage response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        IDocument page = await new HtmlParser().ParseDocumentAsync(await response.Content.ReadAsStringAsync());
        IElement link = Assert.Single(page.QuerySelectorAll("a"), a => a.TextContent.Trim() == "Back to browsing");
        Assert.Equal("https://member.test/Join?handler=Cancel", link.GetAttribute("href"));
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public async Task MemberLoginShowsCreateAccountLinkOnlyWhenRegistrationEnabled(
        string registrationEnabled, bool expectCreateAccountLink)
    {
        using WebApplicationFactory<Program> host = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Registration:Enabled", registrationEnabled);
        });
        using HttpClient client = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Add("X-Test-Auth", "anonymous");

        using HttpResponseMessage response = await client.GetAsync("/Account/MemberLogin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        IDocument page = await new HtmlParser().ParseDocumentAsync(await response.Content.ReadAsStringAsync());
        bool hasRegisterLink = page.QuerySelectorAll("a").Any(a => a.TextContent.Trim() == "Create an account");
        Assert.Equal(expectCreateAccountLink, hasRegisterLink);
    }
}
