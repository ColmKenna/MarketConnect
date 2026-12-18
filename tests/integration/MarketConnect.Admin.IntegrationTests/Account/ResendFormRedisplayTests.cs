using System.Net;
using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using MarketConnect.Admin.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MarketConnect.Admin.Tests.Account;

public sealed class ResendFormRedisplayTests(AdminWebFactory factory) : IClassFixture<AdminWebFactory>
{
    private const string Path = "/Account/Resend";

    [Theory]
    [InlineData("", "Password123!")]
    [InlineData("not-an-email", "Password123!")]
    [InlineData("member@example.test", "")]
    public async Task OnPost_InvalidInput_DisplaysFieldValidationErrorsWithoutCredentialError(
        string email, string password)
    {
        using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Add("X-Test-Auth", "anonymous");

        HttpResponseMessage getResponse = await client.GetAsync(Path);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        IDocument getDocument = await GetDocumentAsync(getResponse);
        var tokenInput = getDocument.QuerySelector("input[name='__RequestVerificationToken']") as IHtmlInputElement;
        Assert.NotNull(tokenInput);

        string cookie = getResponse.Headers.GetValues("Set-Cookie")
            .First(value => value.StartsWith(".AspNetCore.Antiforgery", StringComparison.Ordinal));

        var postRequest = new HttpRequestMessage(HttpMethod.Post, Path);
        postRequest.Headers.Add("Cookie", cookie);
        postRequest.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = tokenInput!.Value,
            ["Email"] = email,
            ["Password"] = password
        });

        HttpResponseMessage postResponse = await client.SendAsync(postRequest);
        Assert.Equal(HttpStatusCode.OK, postResponse.StatusCode);

        IDocument postDocument = await GetDocumentAsync(postResponse);
        IElement? summary = postDocument.QuerySelector("form [role='alert']");
        Assert.NotNull(summary);
        Assert.False(string.IsNullOrWhiteSpace(summary!.TextContent));
        Assert.DoesNotContain("Invalid email or password.", summary.TextContent, StringComparison.Ordinal);
        Assert.All(postDocument.QuerySelectorAll("[role='status']"),
            status => Assert.True(string.IsNullOrWhiteSpace(status.TextContent)));
        Assert.DoesNotContain("Check your inbox.", postDocument.Body!.TextContent, StringComparison.Ordinal);
    }

    private static async Task<IDocument> GetDocumentAsync(HttpResponseMessage response)
    {
        string html = await response.Content.ReadAsStringAsync();
        IBrowsingContext context = BrowsingContext.New(AngleSharp.Configuration.Default);
        return await context.OpenAsync(request => request.Content(html));
    }
}
