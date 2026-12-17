using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Entities;
using Duende.IdentityServer.EntityFramework.Mappers;
using MarketConnect.Admin.Tests.Infrastructure;
using MarketConnect.Admin.Services.Clients;
using MarketConnect.Admin.Services.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MarketConnect.Admin.Tests.Clients;

public class ClientValidationTests : IClassFixture<AdminWebFactory>
{
    private readonly AdminWebFactory _factory;

    public ClientValidationTests(AdminWebFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("https://example.com/path")]
    [InlineData("https://example.com?query=value")]
    [InlineData("https://example.com#fragment")]
    [InlineData("https://user@example.com")]
    [InlineData("ftp://example.com")]
    public void TryNormalizeCorsOrigin_NonOriginValues_AreRejected(string value)
    {
        Assert.False(UriValidationHelper.TryNormalizeCorsOrigin(
            value, ValidationConstants.MaxClientCorsOriginLength, out _));
    }

    [Fact]
    public void TryNormalizeCorsOrigin_RootTrailingSlash_IsRemoved()
    {
        Assert.True(UriValidationHelper.TryNormalizeCorsOrigin(
            "https://Example.com:8443/", ValidationConstants.MaxClientCorsOriginLength, out string normalized));
        Assert.Equal("https://example.com:8443", normalized);
    }

    [Fact]
    public async Task Should_RejectNullInput_When_CreatingClient()
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IClientCreateService>();
            await Assert.ThrowsAsync<ArgumentNullException>("input", () => service.CreateClientAsync(null!));
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Should_ReportClientErrorsInOrder_When_SeveralFieldsAreInvalid(bool blank)
    {
        string clientId = blank ? "   " : Guid.NewGuid().ToString("N").PadRight(ValidationConstants.MaxClientIdLength + 1, 'a');
        var input = new ClientCreateInputModel
        {
            ClientId = clientId,
            ClientName = blank ? "   " : new string('n', ValidationConstants.MaxNameLength + 1),
            Description = new string('d', ValidationConstants.MaxDescriptionLength + 1),
            RedirectUris = ["not-a-url", "ftp://example.test/second"],
            PostLogoutRedirectUris = ["/relative"],
            GrantTypes = [new string('g', ValidationConstants.MaxGrantTypeLength + 1)],
            // An oversized scope suppresses the unknown-scope check, so each case pins a different message.
            AllowedScopes = [blank ? "unknown.scope" : new string('s', ValidationConstants.MaxScopeNameLength + 1)],
            CorsOrigins = ["https://example.test/invalid-path", "https://example.test/second-path"]
        };

        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IClientCreateService>();
            ClientCreateResult result = await service.CreateClientAsync(input);

            Assert.Equal(AdminMutationStatus.ValidationFailed, result.Status);
            Assert.Equal(
                ["ClientId", "ClientName", "Description", "RedirectUris", "PostLogoutRedirectUris", "CorsOrigins",
                    "GrantTypes", "AllowedScopes"],
                result.Errors.Keys);
            Assert.Equal(blank ? "Client ID is required." : "Client ID cannot exceed 200 characters.",
                Assert.Single(result.Errors["ClientId"]));
            Assert.Equal("Redirect URI 'not-a-url' must be an absolute HTTP or HTTPS URL.",
                Assert.Single(result.Errors["RedirectUris"]));
            Assert.Equal(
                "CORS origin 'https://example.test/invalid-path' must contain only an HTTP or HTTPS scheme, host, and optional port.",
                Assert.Single(result.Errors["CorsOrigins"]));
            Assert.Equal(blank
                    ? "Scope 'unknown.scope' is not a valid API scope or identity resource."
                    : "Scopes cannot exceed 200 characters.",
                Assert.Single(result.Errors["AllowedScopes"]));
            Assert.Null(result.PlaintextSecret);
            var db = sp.GetRequiredService<ConfigurationDbContext>();
            Assert.False(await db.Clients.AsNoTracking().AnyAsync(c => c.ClientId == clientId.Trim()));
        });
    }

    [Fact]
    public async Task Should_TrimBeforeCheckingLimits_When_ClientFieldsAreAtMaximumLength()
    {
        string id = Guid.NewGuid().ToString("N").PadRight(ValidationConstants.MaxClientIdLength, 'x');
        string name = new('n', ValidationConstants.MaxNameLength);
        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IClientCreateService>();
            var result = await service.CreateClientAsync(new ClientCreateInputModel
            {
                ClientId = $" {id} ",
                ClientName = $" {name} ",
                SelectedPreset = "m2m",
                RequireClientSecret = true,
                GrantTypes = ["client_credentials"]
            });

            Assert.True(result.Success, result.ErrorMessage);
            var db = sp.GetRequiredService<ConfigurationDbContext>();
            Assert.Equal(name, await db.Clients.Where(c => c.ClientId == id).Select(c => c.ClientName).SingleAsync());
        });
    }

    [Fact]
    public async Task Should_ReturnFieldErrorsWithoutMutation_When_AuthenticationInputIsMissing()
    {
        string id = $"auth-null-{Guid.NewGuid():N}";
        await _factory.RunInScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<ConfigurationDbContext>();
            db.Clients.Add(new Duende.IdentityServer.Models.Client
            {
                ClientId = id,
                AllowedGrantTypes = ["client_credentials"]
            }.ToEntity());
            await db.SaveChangesAsync();

            var service = sp.GetRequiredService<ClientDetailsService>();
            var result = await service.UpdateClientAuthenticationAsync(ClientId.Create(id), null!);

            Assert.Equal(AdminMutationStatus.ValidationFailed, result.Status);
            Assert.Equal("Authentication settings are required.", Assert.Single(result.Errors["Input"]));
            Assert.Equal("At least one grant type must be selected.", Assert.Single(result.Errors["Input.GrantTypes"]));
            Assert.Equal("client_credentials", await db.Clients.Where(c => c.ClientId == id)
                .SelectMany(c => c.AllowedGrantTypes).Select(g => g.GrantType).SingleAsync());
        });
    }

    [Fact]
    public async Task Should_PreserveFirstOccurrenceOrder_When_NormalizingAuthenticationEndpoints()
    {
        var id = ClientId.Create($"endpoints-{Guid.NewGuid():N}");
        await _factory.RunInScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<ConfigurationDbContext>();
            db.Clients.Add(new Duende.IdentityServer.Models.Client
            {
                ClientId = id.Value,
                RequireClientSecret = false,
                RequirePkce = true,
                AllowedGrantTypes = ["authorization_code"],
                RedirectUris = ["https://old.example.test/callback"]
            }.ToEntity());
            await db.SaveChangesAsync();

            var service = sp.GetRequiredService<IClientAuthenticationService>();
            var result = await service.UpdateClientAuthenticationAsync(id, new ClientAuthenticationInputModel
            {
                RequirePkce = true,
                GrantTypes = ["authorization_code"],
                RedirectUris = [" https://z.test/A ", "https://a.test/b", "https://z.test/A", "https://z.test/a"],
                CorsOrigins = ["https://Z.test/", "https://a.test", "https://z.test"]
            });
            Assert.True(result.Succeeded, result.ErrorMessage);
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            var saved = await sp.GetRequiredService<IClientAuthenticationService>().GetClientAuthenticationAsync(id);
            Assert.NotNull(saved);
            Assert.Equal(["https://z.test/A", "https://a.test/b", "https://z.test/a"], saved.RedirectUris);
            Assert.Equal(["https://z.test", "https://a.test"], saved.AllowedCorsOrigins);
        });
    }

    [Fact]
    public async Task CreateClientAsync_CorsOrigins_AreNormalizedAndDeduplicated()
    {
        string clientId = $"cors-create-{Guid.NewGuid():N}";
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext configurationDb = sp.GetRequiredService<ConfigurationDbContext>();
            if (!await configurationDb.IdentityResources.AnyAsync(resource => resource.Name == "openid"))
            {
                configurationDb.IdentityResources.Add(new IdentityResource
                {
                    Name = "openid",
                    DisplayName = "OpenID"
                });
                await configurationDb.SaveChangesAsync();
            }

            IClientCreateService service = sp.GetRequiredService<IClientCreateService>();
            ClientCreateResult result = await service.CreateClientAsync(new ClientCreateInputModel
            {
                ClientId = clientId,
                ClientName = "CORS Normalization Client",
                SelectedPreset = "spa-nobff",
                RequireClientSecret = false,
                GrantTypes = new List<string> { "authorization_code" },
                RedirectUris = new List<string> { "https://example.com/callback" },
                CorsOrigins = new List<string> { "https://EXAMPLE.com/", "https://example.com" }
            });
            Assert.True(result.Success, result.ErrorMessage);
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            Client client = await sp.GetRequiredService<ConfigurationDbContext>().Clients
                .AsNoTracking()
                .Include(entity => entity.AllowedCorsOrigins)
                .SingleAsync(entity => entity.ClientId == clientId);
            Assert.Equal("https://example.com", Assert.Single(client.AllowedCorsOrigins).Origin);
        });
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.com/callback")]
    [InlineData("/relative/path")]
    [InlineData("not-a-url")]
    public async Task CreateClientAsync_InvalidRedirectUri_FailsValidation(string invalidUri)
    {
        string tag = Guid.NewGuid().ToString("N");
        string clientId = $"{tag}-client";

        await _factory.RunInScopeAsync(async sp =>
        {
            IClientCreateService service = sp.GetRequiredService<IClientCreateService>();

            var input = new ClientCreateInputModel
            {
                ClientId = clientId,
                ClientName = "Test Client",
                RedirectUris = new List<string> { invalidUri }
            };

            ClientCreateResult result = await service.CreateClientAsync(input);

            Assert.False(result.Success);
            Assert.Equal(AdminMutationStatus.ValidationFailed, result.Status);
            Assert.True(result.Errors.ContainsKey("RedirectUris"));
        });
    }

    [Fact]
    public async Task CreateClientAsync_UnknownAllowedScope_FailsValidation()
    {
        string tag = Guid.NewGuid().ToString("N");
        string clientId = $"{tag}-client";

        await _factory.RunInScopeAsync(async sp =>
        {
            IClientCreateService service = sp.GetRequiredService<IClientCreateService>();

            var input = new ClientCreateInputModel
            {
                ClientId = clientId,
                ClientName = "Test Client",
                RedirectUris = new List<string> { "https://example.com/callback" },
                AllowedScopes = new List<string> { "unknown.nonexistent.scope" }
            };

            ClientCreateResult result = await service.CreateClientAsync(input);

            Assert.False(result.Success);
            Assert.Equal(AdminMutationStatus.ValidationFailed, result.Status);
            Assert.True(result.Errors.ContainsKey("AllowedScopes"));
        });
    }

    [Fact]
    public async Task CreateClientAsync_OverlongCollectionValues_ReturnsFieldErrorsAndDoesNotMutate()
    {
        string clientId = $"length-create-{Guid.NewGuid():N}";

        await _factory.RunInScopeAsync(async sp =>
        {
            IClientCreateService service = sp.GetRequiredService<IClientCreateService>();
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            var input = new ClientCreateInputModel
            {
                ClientId = clientId,
                ClientName = "Length Validation Client",
                GrantTypes = new List<string> { new('g', ValidationConstants.MaxGrantTypeLength + 1) },
                RedirectUris = new List<string>
                    { "https://example.com/" + new string('r', ValidationConstants.MaxClientRedirectUriLength) },
                PostLogoutRedirectUris = new List<string>
                {
                    "https://example.com/" + new string('p', ValidationConstants.MaxClientPostLogoutRedirectUriLength)
                },
                CorsOrigins = new List<string>
                    { "https://example.com/" + new string('c', ValidationConstants.MaxClientCorsOriginLength) }
            };

            ClientCreateResult result = await service.CreateClientAsync(input);

            Assert.False(result.Success);
            Assert.Equal(AdminMutationStatus.ValidationFailed, result.Status);
            Assert.Contains("GrantTypes", result.Errors.Keys);
            Assert.Contains("RedirectUris", result.Errors.Keys);
            Assert.Contains("PostLogoutRedirectUris", result.Errors.Keys);
            Assert.Contains("CorsOrigins", result.Errors.Keys);
            Assert.False(await db.Clients.AsNoTracking().AnyAsync(client => client.ClientId == clientId));
        });
    }

    [Fact]
    public async Task UpdateClientAuthenticationAsync_InvalidCorsOrigin_FailsValidation()
    {
        string tag = Guid.NewGuid().ToString("N");
        string clientId = $"{tag}-client";

        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            db.Clients.Add(new Duende.IdentityServer.Models.Client
            {
                ClientId = clientId,
                ClientName = "Test Client",
                RequireClientSecret = false,
                RequirePkce = true,
                AllowedGrantTypes = new List<string> { "authorization_code" },
                RedirectUris = new List<string> { "https://example.com/callback" }
            }.ToEntity());
            await db.SaveChangesAsync();
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            ClientDetailsService detailsService = sp.GetRequiredService<ClientDetailsService>();

            var input = new ClientAuthenticationInputModel
            {
                GrantTypes = new List<string> { "authorization_code" },
                RedirectUris = new List<string> { "https://example.com/callback" },
                CorsOrigins = new List<string> { "invalid-origin" }
            };

            AdminMutationResult result =
                await detailsService.UpdateClientAuthenticationAsync(ClientId.Create(clientId), input);

            Assert.False(result.Succeeded);
            Assert.NotNull(result.ErrorMessage);
        });
    }

    [Fact]
    public async Task UpdateClientAuthenticationAsync_CorsOrigins_AreNormalizedAndDeduplicated()
    {
        string clientId = $"cors-edit-{Guid.NewGuid():N}";
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            db.Clients.Add(new Duende.IdentityServer.Models.Client
            {
                ClientId = clientId,
                ClientName = "CORS Edit Client",
                RequireClientSecret = false,
                RequirePkce = true,
                AllowedGrantTypes = new List<string> { "authorization_code" },
                RedirectUris = new List<string> { "https://example.com/callback" }
            }.ToEntity());
            await db.SaveChangesAsync();
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            ClientDetailsService service = sp.GetRequiredService<ClientDetailsService>();
            AdminMutationResult result = await service.UpdateClientAuthenticationAsync(ClientId.Create(clientId),
                new ClientAuthenticationInputModel
                {
                    RequirePkce = true,
                    RequireClientSecret = false,
                    GrantTypes = new List<string> { "authorization_code" },
                    RedirectUris = new List<string> { "https://example.com/callback" },
                    CorsOrigins = new List<string> { "http://LOCALHOST:5173/", "http://localhost:5173" }
                });
            Assert.True(result.Succeeded, result.ErrorMessage);
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            Client client = await sp.GetRequiredService<ConfigurationDbContext>().Clients
                .AsNoTracking()
                .Include(entity => entity.AllowedCorsOrigins)
                .SingleAsync(entity => entity.ClientId == clientId);
            Assert.Equal("http://localhost:5173", Assert.Single(client.AllowedCorsOrigins).Origin);
        });
    }

    [Fact]
    public async Task UpdateClientAuthenticationAsync_OverlongCollectionValues_ReturnsFieldErrorsAndDoesNotMutate()
    {
        string clientId = $"length-edit-{Guid.NewGuid():N}";
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            db.Clients.Add(new Duende.IdentityServer.Models.Client
            {
                ClientId = clientId,
                ClientName = "Length Validation Client",
                RequireClientSecret = false,
                RequirePkce = true,
                AllowedGrantTypes = new List<string> { "authorization_code" },
                RedirectUris = new List<string> { "https://example.com/callback" },
                PostLogoutRedirectUris = new List<string> { "https://example.com/signed-out" },
                AllowedCorsOrigins = new List<string> { "https://example.com" }
            }.ToEntity());
            await db.SaveChangesAsync();
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            ClientDetailsService service = sp.GetRequiredService<ClientDetailsService>();
            var input = new ClientAuthenticationInputModel
            {
                GrantTypes = new List<string> { new('g', ValidationConstants.MaxGrantTypeLength + 1) },
                RedirectUris = new List<string>
                    { "https://example.com/" + new string('r', ValidationConstants.MaxClientRedirectUriLength) },
                PostLogoutRedirectUris = new List<string>
                {
                    "https://example.com/" + new string('p', ValidationConstants.MaxClientPostLogoutRedirectUriLength)
                },
                CorsOrigins = new List<string>
                    { "https://example.com/" + new string('c', ValidationConstants.MaxClientCorsOriginLength) }
            };

            AdminMutationResult result =
                await service.UpdateClientAuthenticationAsync(ClientId.Create(clientId), input);

            Assert.False(result.Succeeded);
            Assert.Equal(AdminMutationStatus.ValidationFailed, result.Status);
            Assert.Contains("Input.GrantTypes", result.Errors.Keys);
            Assert.Contains("Input.RedirectUris", result.Errors.Keys);
            Assert.Contains("Input.PostLogoutRedirectUris", result.Errors.Keys);
            Assert.Contains("Input.CorsOrigins", result.Errors.Keys);
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            Client entity = await db.Clients
                .AsNoTracking()
                .Include(client => client.AllowedGrantTypes)
                .Include(client => client.RedirectUris)
                .Include(client => client.PostLogoutRedirectUris)
                .Include(client => client.AllowedCorsOrigins)
                .SingleAsync(client => client.ClientId == clientId);
            Assert.Equal("authorization_code", entity.AllowedGrantTypes.Single().GrantType);
            Assert.Equal("https://example.com/callback", entity.RedirectUris.Single().RedirectUri);
            Assert.Equal("https://example.com/signed-out",
                entity.PostLogoutRedirectUris.Single().PostLogoutRedirectUri);
            Assert.Equal("https://example.com", entity.AllowedCorsOrigins.Single().Origin);
        });
    }

    [Fact]
    public async Task UpdateClientTokenSettingsAsync_InvalidTokenLifetime_FailsValidation()
    {
        string tag = Guid.NewGuid().ToString("N");
        string clientId = $"{tag}-client";

        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            db.Clients.Add(new Duende.IdentityServer.Models.Client
            {
                ClientId = clientId,
                ClientName = "Test Client",
                RequireClientSecret = false,
                RequirePkce = true,
                AllowedGrantTypes = new List<string> { "authorization_code" },
                RedirectUris = new List<string> { "https://example.com/callback" }
            }.ToEntity());
            await db.SaveChangesAsync();
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            ClientDetailsService detailsService = sp.GetRequiredService<ClientDetailsService>();

            var input = new ClientTokenSettingsInputModel
            {
                AccessTokenLifetime = TokenLifetime.FromSeconds(-1),
                IdentityTokenLifetime = TokenLifetime.FromSeconds(300
                )
            };

            AdminMutationResult result =
                await detailsService.UpdateClientTokenSettingsAsync(ClientId.Create(clientId), input);

            Assert.False(result.Succeeded);
        });
    }
}
