using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace MarketConnect.Admin.Tests.Account;

[Trait("Story", "US-0056")]
public sealed class RegistrationPreviewTests(AdminWebFactory factory) : IClassFixture<AdminWebFactory>
{
    private const string Path = "/Account/Register";
    private const string Password = "Example9!";

    [Fact]
    [Trait("AC", "AC-1")]
    public async Task AnonymousVisitorSeesLabelledRegistrationFieldsAndUncheckedChoices()
    {
        using HttpClient client = CreateAnonymousClient();
        IDocument page = await GetPageAsync(client, Path);

        foreach (string field in new[] { "FullName", "ProfileName", "Email", "Password", "ConfirmPassword", "PrivacyConsent", "IsAdult" })
        {
            Assert.NotNull(page.QuerySelector($"label[for='Input_{field}']"));
            Assert.NotNull(page.QuerySelector($"input#Input_{field}[required]"));
        }

        IElement profile = Assert.IsAssignableFrom<IElement>(page.QuerySelector("#Input_ProfileName"));
        Assert.Contains("profile-name-help", profile.GetAttribute("aria-describedby"));
        Assert.Contains("Other people see this name", page.QuerySelector("#profile-name-help")?.TextContent);
        Assert.NotNull(page.QuerySelector("#privacy-notice"));
        Assert.Empty(page.QuerySelectorAll("input[type=checkbox][checked]"));

        IDocument login = await GetPageAsync(client, "/Account/Login");
        Assert.DoesNotContain(login.QuerySelectorAll("a[href]"), link => link.GetAttribute("href") == Path);
    }

    [Theory]
    [InlineData("PrivacyConsent", "privacy-error", "Agree to the privacy notice")]
    [InlineData("IsAdult", "age-error", "Confirm that you are 18 or older")]
    [Trait("AC", "AC-2")]
    public async Task EachMissingChoiceHasItsOwnError(string field, string errorId, string message)
    {
        IDocument page = await PostAsync(fields => fields.Remove($"Input.{field}"));

        Assert.Contains(message, page.QuerySelector($"#{errorId}")?.TextContent);
        Assert.Null(page.QuerySelector($"#Input_{field}[checked]"));
        Assert.Null(page.QuerySelector("main [role=status]"));
    }

    [Theory]
    [InlineData("Short9!", "Short9!", "password-error", "Use at least 8 characters")]
    [InlineData("Example!", "Example!", "password-error", "Include at least one number")]
    [InlineData("Example9 ", "Example9 ", "password-error", "Include at least one special character")]
    [InlineData(Password, "Otherword8!", "confirm-password-error", "The passwords do not match")]
    [Trait("AC", "AC-3")]
    public async Task PasswordErrorsPreserveNonSecretFieldsAndClearBothPasswords(
        string password, string confirmation, string errorId, string message)
    {
        IDocument page = await PostAsync(fields =>
        {
            fields["Input.Password"] = password;
            fields["Input.ConfirmPassword"] = confirmation;
        });

        Assert.Contains(message, page.QuerySelector($"#{errorId}")?.TextContent);
        Assert.NotNull(page.QuerySelector("[role=alert][tabindex='-1'][autofocus]"));
        Assert.Equal("Sarah Jane Murphy", page.QuerySelector("#Input_FullName")?.GetAttribute("value"));
        Assert.Equal("GardenSarah", page.QuerySelector("#Input_ProfileName")?.GetAttribute("value"));
        Assert.Equal("sarah@example.test", page.QuerySelector("#Input_Email")?.GetAttribute("value"));
        Assert.Equal("true", page.QuerySelector("#Input_ProfileNameEdited")?.GetAttribute("value")?.ToLowerInvariant());
        Assert.Equal(2, page.QuerySelectorAll("input[type=checkbox][checked]").Length);
        Assert.All(page.QuerySelectorAll("input[type=password]"), input =>
            Assert.True(string.IsNullOrEmpty(input.GetAttribute("value"))));
        Assert.DoesNotContain(password, page.DocumentElement.OuterHtml, StringComparison.Ordinal);
        Assert.DoesNotContain(confirmation, page.DocumentElement.OuterHtml, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-1")]
    public async Task BlankProfileNameIsRejected()
    {
        IDocument page = await PostAsync(fields => fields["Input.ProfileName"] = "  ");

        Assert.Contains("Enter a profile name", page.QuerySelector("#profile-name-error")?.TextContent);
    }

    [Fact]
    [Trait("AC", "AC-2")]
    public async Task ValidSubmissionReportsPreviewAndLeavesNoAccount()
    {
        IDocument page = await PostAsync(_ => { });

        Assert.Contains("No account was created and no email was sent", page.QuerySelector("main [role=status]")?.TextContent);
        Assert.Null(page.QuerySelector("main [role=alert]"));

        using IServiceScope scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.DoesNotContain(db.Users, user => user.Email == "sarah@example.test");
    }

    private HttpClient CreateAnonymousClient()
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Add("X-Test-Auth", "anonymous");
        return client;
    }

    private async Task<IDocument> PostAsync(Action<Dictionary<string, string>> edit)
    {
        using HttpClient client = CreateAnonymousClient();
        IDocument initial = await GetPageAsync(client, Path);
        string? token = initial.QuerySelector("input[name=__RequestVerificationToken]")?.GetAttribute("value");
        Assert.False(string.IsNullOrEmpty(token));

        var fields = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Input.FullName"] = "Sarah Jane Murphy",
            ["Input.ProfileName"] = "GardenSarah",
            ["Input.ProfileNameEdited"] = "true",
            ["Input.Email"] = "sarah@example.test",
            ["Input.Password"] = Password,
            ["Input.ConfirmPassword"] = Password,
            ["Input.PrivacyConsent"] = "true",
            ["Input.IsAdult"] = "true"
        };
        edit(fields);
        using var form = new FormUrlEncodedContent(fields);
        using HttpResponseMessage response = await client.PostAsync(Path, form);
        return await ParsePageAsync(response);
    }

    private static async Task<IDocument> GetPageAsync(HttpClient client, string path)
    {
        using HttpResponseMessage response = await client.GetAsync(path);
        return await ParsePageAsync(response);
    }

    private static async Task<IDocument> ParsePageAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await new HtmlParser().ParseDocumentAsync(await response.Content.ReadAsStringAsync());
    }
}
