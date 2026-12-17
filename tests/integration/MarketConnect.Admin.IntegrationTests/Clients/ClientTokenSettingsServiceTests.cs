using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Mappers;
using Duende.IdentityServer.Models;
using MarketConnect.Admin.Tests.Infrastructure;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Services.AuditLogs;
using MarketConnect.Admin.Services.Clients;
using MarketConnect.Admin.Services.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MarketConnect.Admin.Tests.Clients;

public class ClientTokenSettingsServiceTests : IClassFixture<AdminWebFactory>
{
    private readonly AdminWebFactory _factory;

    public ClientTokenSettingsServiceTests(AdminWebFactory factory)
    {
        _factory = factory;
    }

    private async Task SeedClientAsync(Client client)
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext configDb = sp.GetRequiredService<ConfigurationDbContext>();
            configDb.Clients.Add(client.ToEntity());
            await configDb.SaveChangesAsync();
        });
    }

    [Theory]
    // Codes: A = absolute out of range, S = sliding out of range, X = sliding exceeds absolute.
    [InlineData(60, 60, "")]
    [InlineData(60, 61, "X")]
    [InlineData(59, 60, "A,X")]
    [InlineData(60, 59, "S")]
    [InlineData(60, 15552001, "S,X")]
    [InlineData(31536000, 15552000, "")]
    [InlineData(31536001, 15552000, "A")]
    [InlineData(31536000, 15552001, "S")]
    [InlineData(null, null, "")]
    public async Task Should_ValidateRefreshLifetimesBeforeSaving_When_OfflineAccessIsEnabled(
        int? absolute, int? sliding, string codes)
    {
        string[] expectedErrors = codes.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(code => code switch
        {
            "A" => "Input.AbsoluteRefreshTokenLifetime=Absolute Refresh Token Lifetime must be between 60 and 31536000 seconds.",
            "S" => "Input.SlidingRefreshTokenLifetime=Sliding Refresh Token Lifetime must be between 60 and 15552000 seconds.",
            _ => "Input.SlidingRefreshTokenLifetime=Sliding Refresh Token Lifetime cannot exceed the Absolute Refresh Token Lifetime."
        }).ToArray();
        bool valid = expectedErrors.Length == 0;
        string clientId = $"refresh-{Guid.NewGuid():N}";
        await SeedClientAsync(new Client
        {
            ClientId = clientId,
            RequireClientSecret = false,
            RequirePkce = true,
            AllowedGrantTypes = ["authorization_code"],
            RedirectUris = ["https://example.test/callback"],
            AbsoluteRefreshTokenLifetime = 86400,
            SlidingRefreshTokenLifetime = 43200
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IClientTokenSettingsService>();
            var input = new ClientTokenSettingsInputModel
            {
                AccessTokenLifetime = TokenLifetime.FromSeconds(3600),
                IdentityTokenLifetime = TokenLifetime.FromSeconds(300),
                AllowOfflineAccess = true,
                RefreshToken = absolute.HasValue && sliding.HasValue
                    ? new RefreshTokenSettings
                    {
                        AbsoluteLifetime = TokenLifetime.FromSeconds(absolute.Value),
                        SlidingLifetime = TokenLifetime.FromSeconds(sliding.Value)
                    }
                    : null!
            };

            var result = await service.UpdateClientTokenSettingsAsync(ClientId.Create(clientId), input);
            if (valid)
                Assert.True(result.Succeeded, result.ErrorMessage);
            else
            {
                Assert.Equal(AdminMutationStatus.ValidationFailed, result.Status);
                Assert.Equal(expectedErrors,
                    result.Errors.SelectMany(error => error.Value.Select(message => $"{error.Key}={message}")));
            }

            var saved = await sp.GetRequiredService<ConfigurationDbContext>().Clients
                .AsNoTracking().SingleAsync(c => c.ClientId == clientId);
            Assert.Equal(valid, saved.AllowOfflineAccess);
            Assert.Equal(valid ? absolute ?? 2592000 : 86400, saved.AbsoluteRefreshTokenLifetime);
            Assert.Equal(valid ? sliding ?? 1296000 : 43200, saved.SlidingRefreshTokenLifetime);
        });
    }

    [Fact]
    public async Task GetClientTokenSettingsAsync_NonExistentClient_ReturnsNull()
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            IClientTokenSettingsService service = sp.GetRequiredService<IClientTokenSettingsService>();
            ClientTokenSettingsModel? result =
                await service.GetClientTokenSettingsAsync(ClientId.Create("non-existent-client-id-xyz"));
            Assert.Null(result);
        });
    }

    [Fact]
    public async Task GetClientTokenSettingsAsync_ExistingClient_ReturnsCurrentSettings()
    {
        string clientId = "token-settings-" + Guid.NewGuid().ToString("N");
        await SeedClientAsync(new Client
        {
            ClientId = clientId,
            ClientName = "Token Settings Client",
            AccessTokenLifetime = 3600,
            IdentityTokenLifetime = 300,
            RequireConsent = false,
            AllowOfflineAccess = true
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            IClientTokenSettingsService service = sp.GetRequiredService<IClientTokenSettingsService>();
            ClientTokenSettingsModel? result = await service.GetClientTokenSettingsAsync(ClientId.Create(clientId));

            Assert.NotNull(result);
            Assert.Equal(3600, result!.AccessTokenLifetime.Seconds);
            Assert.Equal(300, result.IdentityTokenLifetime.Seconds);
            Assert.False(result.RequireConsent);
            Assert.True(result.AllowOfflineAccess);
        });
    }

    [Fact]
    public async Task UpdateClientTokenSettingsAsync_ExistingClient_UpdatesAllFields()
    {
        string clientId = "token-settings-update-" + Guid.NewGuid().ToString("N");
        await SeedClientAsync(new Client
        {
            ClientId = clientId,
            ClientName = "Token Settings Update Client",
            RequireClientSecret = false,
            RequirePkce = true,
            AllowedGrantTypes = new[] { "authorization_code" },
            RedirectUris = new[] { "https://example.test/callback" },
            AccessTokenLifetime = 3600,
            IdentityTokenLifetime = 300,
            RequireConsent = false,
            AllowOfflineAccess = false,
            RefreshTokenUsage = TokenUsage.ReUse,
            RefreshTokenExpiration = TokenExpiration.Absolute,
            AbsoluteRefreshTokenLifetime = 86400,
            SlidingRefreshTokenLifetime = 43200
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            IClientTokenSettingsService service = sp.GetRequiredService<IClientTokenSettingsService>();

            var input = new ClientTokenSettingsInputModel
            {
                AccessTokenLifetime = TokenLifetime.FromSeconds(7200),
                IdentityTokenLifetime = TokenLifetime.FromSeconds(600),
                RequireConsent = true,
                AllowOfflineAccess = true,
                RefreshToken = new RefreshTokenSettings
                {
                    Usage = TokenUsage.OneTimeOnly,
                    Expiration = TokenExpiration.Sliding,
                    AbsoluteLifetime = TokenLifetime.FromSeconds(172800),
                    SlidingLifetime = TokenLifetime.FromSeconds(72000)
                }
            };

            AdminMutationResult updateResult =
                await service.UpdateClientTokenSettingsAsync(ClientId.Create(clientId), input);
            Assert.True(updateResult.Succeeded, updateResult.ErrorMessage);

            ClientTokenSettingsModel? result = await service.GetClientTokenSettingsAsync(ClientId.Create(clientId));
            Assert.NotNull(result);
            Assert.Equal(7200, result!.AccessTokenLifetime.Seconds);
            Assert.Equal(600, result.IdentityTokenLifetime.Seconds);
            Assert.True(result.RequireConsent);
            Assert.True(result.AllowOfflineAccess);
            Assert.Equal(TokenUsage.OneTimeOnly, result.RefreshToken.Usage);
            Assert.Equal(TokenExpiration.Sliding, result.RefreshToken.Expiration);
            Assert.Equal(172800, result.RefreshToken.AbsoluteLifetime.Seconds);
            Assert.Equal(72000, result.RefreshToken.SlidingLifetime.Seconds);

            AuditLogEntry audit = await sp.GetRequiredService<ApplicationDbContext>().AuditLogEntries
                .SingleAsync(entry => entry.Category == AuditCategory.Client
                                      && entry.Action == AuditAction.UpdateTokenSettings
                                      && entry.TargetId == clientId);
            Assert.Contains("AccessTokenLifetime", audit.OldValuesJson);
            Assert.Contains("SlidingLifetime", audit.NewValuesJson);
            Assert.DoesNotContain("Secret", audit.NewValuesJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Password", audit.NewValuesJson, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public async Task UpdateClientTokenSettingsAsync_DisablingOfflineAccess_RetainsRefreshConfiguration()
    {
        string clientId = "token-settings-disable-" + Guid.NewGuid().ToString("N");
        await SeedClientAsync(new Client
        {
            ClientId = clientId,
            ClientName = "Disable Offline Access Client",
            RequireClientSecret = false,
            RequirePkce = true,
            AllowedGrantTypes = new[] { "authorization_code" },
            RedirectUris = new[] { "https://example.test/callback" },
            AllowOfflineAccess = true,
            RefreshTokenUsage = TokenUsage.OneTimeOnly,
            RefreshTokenExpiration = TokenExpiration.Sliding,
            AbsoluteRefreshTokenLifetime = 172800,
            SlidingRefreshTokenLifetime = 72000
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            IClientTokenSettingsService service = sp.GetRequiredService<IClientTokenSettingsService>();
            AdminMutationResult result = await service.UpdateClientTokenSettingsAsync(ClientId.Create(clientId),
                new ClientTokenSettingsInputModel
                {
                    AccessTokenLifetime = TokenLifetime.FromSeconds(3600),
                    IdentityTokenLifetime = TokenLifetime.FromSeconds(300),
                    AllowOfflineAccess = false,
                    RefreshToken = new RefreshTokenSettings
                    {
                        Usage = TokenUsage.ReUse,
                        Expiration = TokenExpiration.Absolute,
                        AbsoluteLifetime = TokenLifetime.FromSeconds(60),
                        SlidingLifetime = TokenLifetime.FromSeconds(60)
                    }
                });

            Assert.True(result.Succeeded, result.ErrorMessage);
            ClientTokenSettingsModel? saved = await service.GetClientTokenSettingsAsync(ClientId.Create(clientId));
            Assert.NotNull(saved);
            Assert.False(saved!.AllowOfflineAccess);
            Assert.Equal(TokenUsage.OneTimeOnly, saved.RefreshToken.Usage);
            Assert.Equal(TokenExpiration.Sliding, saved.RefreshToken.Expiration);
            Assert.Equal(172800, saved.RefreshToken.AbsoluteLifetime.Seconds);
            Assert.Equal(72000, saved.RefreshToken.SlidingLifetime.Seconds);
        });
    }

    [Fact]
    public async Task UpdateClientTokenSettingsAsync_NonExistentClient_ReturnsFalse()
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            IClientTokenSettingsService service = sp.GetRequiredService<IClientTokenSettingsService>();
            AdminMutationResult result = await service.UpdateClientTokenSettingsAsync(
                ClientId.Create("non-existent-client-id-abc"), new ClientTokenSettingsInputModel
                {
                    AccessTokenLifetime = TokenLifetime.FromSeconds(3600),
                    IdentityTokenLifetime = TokenLifetime.FromSeconds(300)
                });
            Assert.Equal(AdminMutationStatus.NotFound, result.Status);
        });
    }

    [Theory]
    [InlineData(86401, 300, "Input.AccessTokenLifetime")]
    [InlineData(3600, 3601, "Input.IdentityTokenLifetime")]
    public async Task UpdateClientTokenSettingsAsync_AboveUiMaximum_IsFieldKeyedAndDoesNotMutate(
        int accessLifetime,
        int identityLifetime,
        string expectedField)
    {
        string clientId = "token-settings-invalid-" + Guid.NewGuid().ToString("N");
        await SeedClientAsync(new Client
        {
            ClientId = clientId,
            ClientName = "Token Settings Validation Client",
            RequireClientSecret = false,
            RequirePkce = true,
            AllowedGrantTypes = new[] { "authorization_code" },
            RedirectUris = new[] { "https://example.test/callback" },
            AccessTokenLifetime = 3600,
            IdentityTokenLifetime = 300
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            IClientTokenSettingsService service = sp.GetRequiredService<IClientTokenSettingsService>();
            AdminMutationResult result = await service.UpdateClientTokenSettingsAsync(ClientId.Create(clientId),
                new ClientTokenSettingsInputModel
                {
                    AccessTokenLifetime = TokenLifetime.FromSeconds(accessLifetime),
                    IdentityTokenLifetime = TokenLifetime.FromSeconds(identityLifetime)
                });

            Assert.Equal(AdminMutationStatus.ValidationFailed, result.Status);
            Assert.True(result.Errors.ContainsKey(expectedField));

            Duende.IdentityServer.EntityFramework.Entities.Client persisted = await sp
                .GetRequiredService<ConfigurationDbContext>().Clients
                .AsNoTracking().SingleAsync(client => client.ClientId == clientId);
            Assert.Equal(3600, persisted.AccessTokenLifetime);
            Assert.Equal(300, persisted.IdentityTokenLifetime);
        });
    }
}
