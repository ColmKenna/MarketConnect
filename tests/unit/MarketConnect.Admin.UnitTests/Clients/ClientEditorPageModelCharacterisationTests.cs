using MarketConnect.Admin.Pages.Admin.Clients;
using MarketConnect.Admin.Services.Clients;
using MarketConnect.Admin.Services.Validation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Moq;

namespace MarketConnect.Admin.Tests.Clients;

public class ClientEditorPageModelCharacterisationTests
{
    [Fact]
    public async Task AuthenticationPost_ServiceValidationFailure_ReloadsClientDisplayAndAddsServiceErrors()
    {
        var service = new Mock<IClientAuthenticationService>();
        service.Setup(s => s.UpdateClientAuthenticationAsync(ClientId.Create("client-1"),
                It.IsAny<ClientAuthenticationInputModel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(AdminMutationResult.ValidationFailure("Input.RedirectUris",
                "The redirect URI is already assigned to another client."));
        service.Setup(s => s.GetClientAuthenticationAsync(ClientId.Create("client-1"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClientAuthenticationModel
            {
                ClientId = ClientId.Create("client-1"),
                ClientName = "Client One",
                GrantTypes = new List<string> { "authorization_code" }
            });
        var model = new AuthenticationModel(service.Object)
        {
            Id = "client-1",
            Input = new AuthenticationInputModel
            {
                GrantTypes = new List<string> { "authorization_code" },
                RedirectUris = new List<string> { "https://example.test/signin" }
            }
        };

        IActionResult result = await model.OnPostAsync(CancellationToken.None);

        Assert.IsType<PageResult>(result);
        Assert.Equal("Client One", model.ClientNameDisplay);
        Assert.Equal(1, model.ActiveTabIndex);
        Assert.Equal("The redirect URI is already assigned to another client.",
            model.ModelState["Input.RedirectUris"]!.Errors.Single().ErrorMessage);
    }

    [Fact]
    public async Task AuthenticationPost_Tab0ErrorWithTab1ValuesPresent_KeepsTab0Active()
    {
        var service = new Mock<IClientAuthenticationService>();
        service.Setup(s => s.GetClientAuthenticationAsync(ClientId.Create("client-1"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClientAuthenticationModel
            {
                ClientId = ClientId.Create("client-1"),
                ClientName = "Client One",
                GrantTypes = new List<string> { "authorization_code" }
            });
        var model = new AuthenticationModel(service.Object)
        {
            Id = "client-1",
            Input = new AuthenticationInputModel
            {
                GrantTypes = new List<string>(),
                RedirectUris = new List<string> { "https://example.test/signin" }
            }
        };
        model.ModelState.SetModelValue("Input.RedirectUris", "https://example.test/signin", "https://example.test/signin");

        IActionResult result = await model.OnPostAsync(CancellationToken.None);

        Assert.IsType<PageResult>(result);
        Assert.Equal(0, model.ActiveTabIndex);
    }

    [Fact]
    public async Task TokenSettingsPost_ServiceValidationFailure_ReloadsClientDisplayAndSelectsConsentTab()
    {
        var service = new Mock<IClientTokenSettingsService>();
        service.Setup(s => s.UpdateClientTokenSettingsAsync(ClientId.Create("client-1"),
                It.IsAny<ClientTokenSettingsInputModel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(AdminMutationResult.ValidationFailure("Input.SlidingRefreshTokenLifetime",
                "Sliding Refresh Token Lifetime cannot exceed the Absolute Refresh Token Lifetime."));
        service.Setup(s => s.GetClientTokenSettingsAsync(ClientId.Create("client-1"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClientTokenSettingsModel
            {
                ClientId = ClientId.Create("client-1"),
                ClientName = "Client One"
            });
        var model = new TokenSettingsModel(service.Object)
        {
            Id = "client-1",
            Input = new TokenSettingsInputModel
            {
                AccessTokenLifetime = ValidationConstants.MinAccessTokenLifetime,
                IdentityTokenLifetime = ValidationConstants.MinIdentityTokenLifetime,
                AllowOfflineAccess = true
            }
        };

        IActionResult result = await model.OnPostAsync(CancellationToken.None);

        Assert.IsType<PageResult>(result);
        Assert.Equal("Client One", model.ClientNameDisplay);
        Assert.Equal(1, model.ActiveTabIndex);
        Assert.Equal("Sliding Refresh Token Lifetime cannot exceed the Absolute Refresh Token Lifetime.",
            model.ModelState["Input.SlidingRefreshTokenLifetime"]!.Errors.Single().ErrorMessage);
    }

    [Fact]
    public async Task TokenSettingsPost_Tab0ModelErrorWithCheckboxesPosted_KeepsTab0Active()
    {
        var service = new Mock<IClientTokenSettingsService>();
        service.Setup(s => s.GetClientTokenSettingsAsync(ClientId.Create("client-1"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClientTokenSettingsModel
            {
                ClientId = ClientId.Create("client-1"),
                ClientName = "Client One"
            });
        var model = new TokenSettingsModel(service.Object)
        {
            Id = "client-1",
            Input = new TokenSettingsInputModel
            {
                AccessTokenLifetime = 10,
                IdentityTokenLifetime = ValidationConstants.MinIdentityTokenLifetime
            }
        };
        model.ModelState.SetModelValue("Input.RequireConsent", "false", "false");
        model.ModelState.SetModelValue("Input.AllowOfflineAccess", "false", "false");
        model.ModelState.AddModelError("Input.AccessTokenLifetime", "Access Token Lifetime is out of range.");

        IActionResult result = await model.OnPostAsync(CancellationToken.None);

        Assert.IsType<PageResult>(result);
        Assert.Equal(0, model.ActiveTabIndex);
    }

    [Fact]
    public async Task SecretsPostGenerate_ServiceExpirationError_ActivatesGenerateTab()
    {
        var secretsService = new Mock<IClientSecretsService>();
        secretsService.Setup(s => s.GenerateClientSecretAsync(
                ClientId.Create("client-1"), It.IsAny<string?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ClientSecretGenerateResult.ValidationFailure("Expiration",
                "Expiration date must be in the future."));
        secretsService.Setup(s => s.GetClientSecretsAsync(ClientId.Create("client-1"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClientSecretsModel
            {
                ClientId = ClientId.Create("client-1"),
                ClientName = "Client One"
            });
        var revealService = new Mock<MarketConnect.Admin.Services.SecretReveals.ISecretRevealService>();
        var model = new SecretsModel(secretsService.Object, revealService.Object)
        {
            Id = "client-1",
            Expiration = DateTime.UtcNow.AddDays(-1)
        };

        IActionResult result = await model.OnPostGenerateAsync(CancellationToken.None);

        Assert.IsType<PageResult>(result);
        Assert.Equal(1, model.ActiveTabIndex);
        Assert.Equal("Expiration date must be in the future.",
            model.ModelState["Expiration"]!.Errors.Single().ErrorMessage);
    }
}