using MarketConnect.Admin.Pages.Account;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Moq;

namespace MarketConnect.Admin.UnitTests.Pages.Account;

public sealed class AccountPageModelLinksTests
{
    [Theory]
    [InlineData("Development", "true", true)]
    [InlineData("Testing", "true", true)]
    [InlineData("Production", "true", false)]
    [InlineData("Staging", "true", false)]
    [InlineData("Development", "false", false)]
    [InlineData("Testing", "false", false)]
    public void MemberLoginRegistrationEnabledRequiresDevelopmentOrTestingEnvironment(
        string environmentName, string configValue, bool expected)
    {
        IConfiguration configuration = BuildConfig(new Dictionary<string, string?>
        {
            ["Registration:Enabled"] = configValue
        });
        var environment = new Mock<IWebHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns(environmentName);

        var model = new MemberLoginModel(null!, null!, null!, configuration, environment.Object, TimeProvider.System);

        Assert.Equal(expected, model.RegistrationEnabled);
    }

    [Theory]
    [InlineData(null, "https://localhost:5010/Join?handler=Cancel")]
    [InlineData("https://member.test", "https://member.test/Join?handler=Cancel")]
    [InlineData("https://member.test/", "https://member.test/Join?handler=Cancel")]
    public void MemberLoginAndRegisterCancelUrlUseConfiguredMemberUriOrFallback(string? memberUri, string expected)
    {
        var values = new Dictionary<string, string?>();
        if (memberUri != null) values["Clients:MemberUri"] = memberUri;
        IConfiguration configuration = BuildConfig(values);
        var environment = new Mock<IWebHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns("Testing");

        var loginModel = new MemberLoginModel(null!, null!, null!, configuration, environment.Object, TimeProvider.System);
        var registerModel = new RegisterModel(null!, configuration, environment.Object);

        Assert.Equal(expected, loginModel.CancelUrl);
        Assert.Equal(expected, registerModel.CancelUrl);
    }

    [Theory]
    [InlineData(null, "https://localhost:5010/")]
    [InlineData("https://member.test", "https://member.test/")]
    [InlineData("https://member.test/", "https://member.test/")]
    public void ConfirmEmailSignInUrlUsesConfiguredMemberUriOrFallback(string? memberUri, string expected)
    {
        var values = new Dictionary<string, string?>();
        if (memberUri != null) values["Clients:MemberUri"] = memberUri;
        IConfiguration configuration = BuildConfig(values);

        var model = new ConfirmEmailModel(null!, configuration);

        Assert.Equal(expected, model.SignInUrl);
    }

    private static IConfiguration BuildConfig(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}
