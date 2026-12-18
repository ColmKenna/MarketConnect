using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Entities;
using Duende.IdentityServer.EntityFramework.Mappers;
using Duende.IdentityServer.Validation;
using MarketConnect.Admin.Tests.Infrastructure;
using MarketConnect.Admin.Services.AuditLogs;
using MarketConnect.Admin.Services.Clients;
using MarketConnect.Admin.Services.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Client = Duende.IdentityServer.Models.Client;
using IdentityResource = Duende.IdentityServer.Models.IdentityResource;

namespace MarketConnect.Admin.Tests.Clients;

public class ClientCreateServiceTests : IClassFixture<AdminWebFactory>
{
    private readonly AdminWebFactory _factory;

    public ClientCreateServiceTests(AdminWebFactory factory)
    {
        _factory = factory;
    }

    private async Task SeedIdentityScopesAsync()
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            if (!await db.IdentityResources.AnyAsync(resource => resource.Name == "openid"))
            {
                db.IdentityResources.Add(new IdentityResource("openid", new[] { "sub" }).ToEntity());
                db.IdentityResources.Add(new IdentityResource("profile", new[] { "name" }).ToEntity());
                await db.SaveChangesAsync();
            }
        });
    }

    [Fact]
    public async Task Should_CreateClient_WithPresetDefaults_AndGenerateHashedSecret()
    {
        await SeedIdentityScopesAsync();
        string clientId = $"test-web-{Guid.NewGuid():N}";
        var input = new ClientCreateInputModel
        {
            ClientId = clientId,
            ClientName = "Test Web Client",
            Description = "Web Application Preset Test",
            SelectedPreset = "web",
            RequirePkce = true,
            RequireClientSecret = true,
            GrantTypes = new List<string> { "authorization_code" },
            RedirectUris = new List<string> { "https://localhost:5001/signin-oidc" },
            PostLogoutRedirectUris = new List<string> { "https://localhost:5001/signout-callback-oidc" },
            CorsOrigins = new List<string>(),
            AllowedScopes = new List<string> { "openid", "profile" }
        };

        ClientCreateResult result = default!;
        await _factory.RunInScopeAsync(async sp =>
        {
            IClientCreateService service = sp.GetRequiredService<IClientCreateService>();
            result = await service.CreateClientAsync(input);
        });

        Assert.True(result.Success);
        Assert.Equal(clientId, result.ClientId);
        Assert.False(string.IsNullOrWhiteSpace(result.PlaintextSecret));

        // Verify entity in database
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            Duende.IdentityServer.EntityFramework.Entities.Client? client = await db.Clients
                .Include(c => c.AllowedGrantTypes)
                .Include(c => c.RedirectUris)
                .Include(c => c.PostLogoutRedirectUris)
                .Include(c => c.ClientSecrets)
                .Include(c => c.AllowedScopes)
                .FirstOrDefaultAsync(c => c.ClientId == clientId);

            Assert.NotNull(client);
            Assert.Equal("Test Web Client", client.ClientName);
            Assert.True(client.RequirePkce);
            Assert.True(client.RequireClientSecret);
            Assert.Contains(client.AllowedGrantTypes, g => g.GrantType == "authorization_code");
            Assert.Contains(client.RedirectUris, r => r.RedirectUri == "https://localhost:5001/signin-oidc");
            Assert.Contains(client.AllowedScopes, s => s.Scope == "openid");

            Assert.Single(client.ClientSecrets);
            // Secret in DB must be hashed, not plaintext
            Assert.NotEqual(result.PlaintextSecret, client.ClientSecrets.First().Value);
        });
    }

    [Theory]
    [InlineData("web", false, "authorization_code", "openid,profile")]
    [InlineData("", false, "authorization_code", "openid,profile")]
    [InlineData("m2m", true, "client_credentials", "")]
    public async Task Should_ApplyPresetDefaults_When_GrantsAndScopesAreOmitted(
        string preset, bool requireSecret, string grantType, string scopes)
    {
        await SeedIdentityScopesAsync();
        string clientId = $"defaults-{Guid.NewGuid():N}";

        await _factory.RunInScopeAsync(async sp =>
        {
            IClientCreateService service = sp.GetRequiredService<IClientCreateService>();
            ClientCreateResult result = await service.CreateClientAsync(new ClientCreateInputModel
            {
                ClientId = clientId,
                ClientName = "Defaults",
                SelectedPreset = preset,
                RequirePkce = !requireSecret,
                RequireClientSecret = requireSecret,
                RedirectUris = requireSecret ? [] : ["https://defaults.example.test/callback"]
            });
            Assert.True(result.Success, result.ErrorMessage);
            Assert.Equal(requireSecret, result.PlaintextSecret is not null);
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            var client = await db.Clients.AsNoTracking()
                .Include(c => c.AllowedGrantTypes)
                .Include(c => c.AllowedScopes)
                .Include(c => c.Properties)
                .SingleAsync(c => c.ClientId == clientId);
            Assert.Equal(grantType, Assert.Single(client.AllowedGrantTypes).GrantType);
            Assert.Equal(scopes, string.Join(',', client.AllowedScopes.Select(s => s.Scope).Order()));
            Assert.Equal(3600, client.AccessTokenLifetime);
            Assert.Equal(300, client.IdentityTokenLifetime);
            Assert.True(client.Enabled);
            Assert.Equal(preset == "" ? null : preset, client.Properties.SingleOrDefault(p => p.Key == ClientCreateService.PresetPropertyKey)?.Value);
        });
    }

    [Fact]
    public async Task Should_FailCreation_When_ClientIdAlreadyExists()
    {
        string clientId = $"dup-client-{Guid.NewGuid():N}";
        var input = new ClientCreateInputModel
        {
            ClientId = clientId,
            ClientName = "Initial Client",
            SelectedPreset = "m2m",
            RequirePkce = false,
            RequireClientSecret = true,
            GrantTypes = new List<string> { "client_credentials" }
        };

        await _factory.RunInScopeAsync(async sp =>
        {
            IClientCreateService service = sp.GetRequiredService<IClientCreateService>();
            ClientCreateResult initialResult = await service.CreateClientAsync(input);
            Assert.True(initialResult.Success);
        });

        // Attempt duplicate creation
        ClientCreateResult dupResult = default!;
        await _factory.RunInScopeAsync(async sp =>
        {
            IClientCreateService service = sp.GetRequiredService<IClientCreateService>();
            dupResult = await service.CreateClientAsync(input);
        });

        Assert.False(dupResult.Success);
        Assert.Contains("already exists", dupResult.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Should_CreatePublicClient_WithoutSecret_When_RequireSecretIsFalse()
    {
        await SeedIdentityScopesAsync();
        string clientId = $"test-spa-{Guid.NewGuid():N}";
        var input = new ClientCreateInputModel
        {
            ClientId = clientId,
            ClientName = "SPA Client Public",
            SelectedPreset = "spa-nobff",
            RequirePkce = true,
            RequireClientSecret = false,
            GrantTypes = new List<string> { "authorization_code" },
            RedirectUris = new List<string> { "https://localhost:3000/callback" },
            CorsOrigins = new List<string> { "https://localhost:3000" }
        };

        ClientCreateResult result = default!;
        await _factory.RunInScopeAsync(async sp =>
        {
            IClientCreateService service = sp.GetRequiredService<IClientCreateService>();
            result = await service.CreateClientAsync(input);
        });

        Assert.True(result.Success);
        Assert.Null(result.PlaintextSecret);

        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            Duende.IdentityServer.EntityFramework.Entities.Client? client = await db.Clients
                .Include(c => c.ClientSecrets)
                .Include(c => c.AllowedCorsOrigins)
                .FirstOrDefaultAsync(c => c.ClientId == clientId);

            Assert.NotNull(client);
            Assert.False(client.RequireClientSecret);
            Assert.Empty(client.ClientSecrets);
            Assert.Contains(client.AllowedCorsOrigins, o => o.Origin == "https://localhost:3000");
        });
    }

    [Fact]
    public async Task Should_PersistSelectedPresetAsClientProperty_When_ClientCreated()
    {
        string clientId = $"test-preset-{Guid.NewGuid():N}";
        var input = new ClientCreateInputModel
        {
            ClientId = clientId,
            ClientName = "Preset Tracking Client",
            SelectedPreset = "m2m",
            RequirePkce = false,
            RequireClientSecret = true,
            GrantTypes = new List<string> { "client_credentials" }
        };

        await _factory.RunInScopeAsync(async sp =>
        {
            IClientCreateService service = sp.GetRequiredService<IClientCreateService>();
            ClientCreateResult result = await service.CreateClientAsync(input);
            Assert.True(result.Success);
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            Duende.IdentityServer.EntityFramework.Entities.Client? client = await db.Clients
                .Include(c => c.Properties)
                .FirstOrDefaultAsync(c => c.ClientId == clientId);

            Assert.NotNull(client);
            ClientProperty? presetProperty =
                client!.Properties.FirstOrDefault(p => p.Key == ClientCreateService.PresetPropertyKey);
            Assert.NotNull(presetProperty);
            Assert.Equal("m2m", presetProperty!.Value);
        });
    }

    [Fact]
    public async Task CloneClientAsync_CopiesConfigurationButGeneratesANewSecret()
    {
        await SeedIdentityScopesAsync();
        string tag = Guid.NewGuid().ToString("N");
        string sourceClientId = $"clone-source-{tag}";
        string clonedClientId = $"clone-target-{tag}";

        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            db.Clients.Add(new Client
            {
                ClientId = sourceClientId,
                ClientName = "Source client",
                Description = "Source description",
                Enabled = false,
                RequirePkce = true,
                RequireClientSecret = true,
                AccessTokenLifetime = 1234,
                AllowedGrantTypes = new List<string> { "authorization_code" },
                RedirectUris = new List<string>
                {
                    "https://source.example/signin",
                    "https://source.example/signin-secondary"
                },
                PostLogoutRedirectUris = new List<string>
                {
                    "https://source.example/signout",
                    "https://source.example/signout-secondary"
                },
                AllowedCorsOrigins = new List<string>
                {
                    "https://source.example",
                    "https://source-secondary.example"
                },
                AllowedScopes = new List<string> { "openid", "profile" },
                Properties = new Dictionary<string, string>
                {
                    ["source-property"] = "source-value",
                    ["source-property-secondary"] = "source-value-secondary"
                }
            }.ToEntity());
            await db.SaveChangesAsync();
        });

        ClientCreateResult result = default!;
        await _factory.RunInScopeAsync(async sp =>
        {
            IClientCreateService service = sp.GetRequiredService<IClientCreateService>();
            result = await service.CloneClientAsync(sourceClientId, new ClientCreateInputModel
            {
                ClientId = clonedClientId,
                ClientName = "Cloned client",
                Description = "Cloned description"
            });
        });

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(clonedClientId, result.ClientId);
        Assert.False(string.IsNullOrWhiteSpace(result.PlaintextSecret));

        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            Duende.IdentityServer.EntityFramework.Entities.Client clone = await db.Clients
                .AsNoTracking()
                .Include(client => client.AllowedGrantTypes)
                .Include(client => client.RedirectUris)
                .Include(client => client.PostLogoutRedirectUris)
                .Include(client => client.AllowedCorsOrigins)
                .Include(client => client.AllowedScopes)
                .Include(client => client.Properties)
                .Include(client => client.ClientSecrets)
                .SingleAsync(client => client.ClientId == clonedClientId);

            Assert.Equal("Cloned client", clone.ClientName);
            Assert.Equal("Cloned description", clone.Description);
            Assert.False(clone.Enabled);
            Assert.True(clone.RequirePkce);
            Assert.True(clone.RequireClientSecret);
            Assert.Equal(1234, clone.AccessTokenLifetime);
            Assert.Equal("authorization_code", Assert.Single(clone.AllowedGrantTypes).GrantType);
            Assert.Equal(
                new[] { "https://source.example/signin", "https://source.example/signin-secondary" },
                clone.RedirectUris.Select(uri => uri.RedirectUri).OrderBy(uri => uri));
            Assert.Equal(
                new[] { "https://source.example/signout", "https://source.example/signout-secondary" },
                clone.PostLogoutRedirectUris.Select(uri => uri.PostLogoutRedirectUri).OrderBy(uri => uri));
            Assert.Equal(
                new[] { "https://source-secondary.example", "https://source.example" },
                clone.AllowedCorsOrigins.Select(origin => origin.Origin).OrderBy(origin => origin));
            Assert.Equal(new[] { "openid", "profile" },
                clone.AllowedScopes.Select(scope => scope.Scope).OrderBy(scope => scope));
            Assert.Equal(
                new[]
                {
                    new KeyValuePair<string, string>("source-property", "source-value"),
                    new KeyValuePair<string, string>("source-property-secondary", "source-value-secondary")
                },
                clone.Properties
                    .OrderBy(property => property.Key)
                    .Select(property => new KeyValuePair<string, string>(property.Key, property.Value)));
            Assert.NotEqual(result.PlaintextSecret, Assert.Single(clone.ClientSecrets).Value);
        });
    }

    [Fact]
    public async Task CloneClientAsync_UsesAdditiveSplitQueries_When_SourceHasMultipleCollections()
    {
        await SeedIdentityScopesAsync();
        var tag = Guid.NewGuid().ToString("N");
        var sourceClientId = $"clone-query-source-{tag}";
        var clonedClientId = $"clone-query-target-{tag}";

        await _factory.RunInScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<ConfigurationDbContext>();
            db.Clients.Add(new Client
            {
                ClientId = sourceClientId,
                ClientName = "Query source",
                RequirePkce = true,
                RequireClientSecret = false,
                AllowedGrantTypes = new List<string> { "authorization_code" },
                RedirectUris = new List<string> { "https://query.example/signin" },
                PostLogoutRedirectUris = new List<string> { "https://query.example/signout" },
                AllowedCorsOrigins = new List<string> { "https://query.example" },
                AllowedScopes = new List<string> { "openid", "profile" },
                Properties = new Dictionary<string, string> { ["query-property"] = "query-value" }
            }.ToEntity());
            await db.SaveChangesAsync();
        });

        _factory.ConfigurationCommands.Reset();

        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IClientCreateService>();
            var result = await service.CloneClientAsync(sourceClientId, new ClientCreateInputModel
            {
                ClientId = clonedClientId,
                ClientName = "Query clone"
            });

            Assert.True(result.Success, result.ErrorMessage);
        });

        Assert.Equal(8, _factory.ConfigurationCommands.ReadCount);
    }

    [Fact]
    public async Task CloneClientAsync_MissingSource_ReturnsTheCurrentValidationFailureResult()
    {
        string targetClientId = $"clone-missing-target-{Guid.NewGuid():N}";

        await _factory.RunInScopeAsync(async sp =>
        {
            IClientCreateService service = sp.GetRequiredService<IClientCreateService>();
            ClientCreateResult result = await service.CloneClientAsync("missing-source", new ClientCreateInputModel
            {
                ClientId = targetClientId,
                ClientName = "Target client"
            });

            Assert.False(result.Success);
            Assert.Equal(AdminMutationStatus.ValidationFailed, result.Status);
            Assert.Equal("Source client not found.", result.ErrorMessage);
        });
    }

    [Fact]
    public async Task CloneClientAsync_ExistingTarget_ReturnsConflictWithoutReplacingIt()
    {
        string tag = Guid.NewGuid().ToString("N");
        string sourceClientId = $"clone-duplicate-source-{tag}";
        string targetClientId = $"clone-duplicate-target-{tag}";

        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            db.Clients.AddRange(
                new Client { ClientId = sourceClientId, ClientName = "Source", RequireClientSecret = false }.ToEntity(),
                new Client { ClientId = targetClientId, ClientName = "Existing target", RequireClientSecret = false }
                    .ToEntity());
            await db.SaveChangesAsync();
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            IClientCreateService service = sp.GetRequiredService<IClientCreateService>();
            ClientCreateResult result = await service.CloneClientAsync(sourceClientId, new ClientCreateInputModel
            {
                ClientId = targetClientId,
                ClientName = "Replacement target"
            });

            Assert.False(result.Success);
            Assert.Equal(AdminMutationStatus.Conflict, result.Status);
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            Duende.IdentityServer.EntityFramework.Entities.Client target =
                await db.Clients.AsNoTracking().SingleAsync(client => client.ClientId == targetClientId);
            Assert.Equal("Existing target", target.ClientName);
        });
    }

    [Fact]
    public async Task CreateAndCloneClientAsync_StampInitialSecretsUsingInjectedTimeProvider()
    {
        var createInstant = new DateTimeOffset(2026, 9, 15, 16, 0, 0, TimeSpan.Zero);
        var cloneInstant = createInstant.AddHours(3);
        var fakeTime = new FakeTimeProvider(createInstant);

        string tag = Guid.NewGuid().ToString("N");
        string sourceClientId = $"clock-create-{tag}";
        string clonedClientId = $"clock-clone-{tag}";

        await _factory.RunInScopeAsync(async sp =>
        {
            var service = new ClientCreateService(
                sp.GetRequiredService<ConfigurationDbContext>(),
                sp.GetRequiredService<IAuditWriter>(),
                sp.GetRequiredService<IClientConfigurationValidator>(),
                fakeTime);

            ClientCreateResult createResult = await service.CreateClientAsync(new ClientCreateInputModel
            {
                ClientId = sourceClientId,
                ClientName = "Clock Created Client",
                SelectedPreset = "m2m",
                RequirePkce = false,
                RequireClientSecret = true,
                GrantTypes = new List<string> { "client_credentials" }
            });
            Assert.True(createResult.Success, createResult.ErrorMessage);

            fakeTime.SetUtcNow(cloneInstant);

            ClientCreateResult cloneResult = await service.CloneClientAsync(sourceClientId, new ClientCreateInputModel
            {
                ClientId = clonedClientId,
                ClientName = "Clock Cloned Client"
            });
            Assert.True(cloneResult.Success, cloneResult.ErrorMessage);
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();

            Duende.IdentityServer.EntityFramework.Entities.Client created = await db.Clients
                .AsNoTracking()
                .Include(c => c.ClientSecrets)
                .SingleAsync(c => c.ClientId == sourceClientId);
            Assert.Equal(createInstant.UtcDateTime, Assert.Single(created.ClientSecrets).Created);

            Duende.IdentityServer.EntityFramework.Entities.Client cloned = await db.Clients
                .AsNoTracking()
                .Include(c => c.ClientSecrets)
                .SingleAsync(c => c.ClientId == clonedClientId);
            Assert.Equal(cloneInstant.UtcDateTime, Assert.Single(cloned.ClientSecrets).Created);
        });
    }
}