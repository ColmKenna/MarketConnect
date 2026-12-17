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

/// <summary>
///     Verifies TASK-04 audit coverage for <see cref="ClientCreateService" /> and
///     <see cref="ClientDetailsService" />: both already audited success, but neither
///     audited denial or unexpected-failure outcomes before this task.
/// </summary>
public class ClientAuditCoverageTests : IClassFixture<AdminWebFactory>
{
    private readonly AdminWebFactory _factory;

    public ClientAuditCoverageTests(AdminWebFactory factory)
    {
        _factory = factory;
    }

    private static Client MakeClient(string clientId, string clientName, bool enabled = true)
    {
        return new Client
        {
            ClientId = clientId,
            ClientName = clientName,
            Description = "Test description",
            Enabled = enabled,
            RequirePkce = true,
            RequireClientSecret = true,
            AllowedGrantTypes = new List<string> { "authorization_code" },
            RedirectUris = new List<string> { "https://localhost:5001/signin-oidc" },
            AllowedCorsOrigins = new List<string>(),
            ClientSecrets = new List<Secret> { new("hashed_secret") },
            AllowedScopes = new List<string> { "openid", "profile" }
        };
    }

    private async Task SeedAsync(params Client[] clients)
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext configDb = sp.GetRequiredService<ConfigurationDbContext>();
            foreach (Client client in clients) configDb.Clients.Add(client.ToEntity());
            await configDb.SaveChangesAsync();
        });
    }

    private async Task SeedIdentityScopesAsync()
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext configDb = sp.GetRequiredService<ConfigurationDbContext>();
            if (!await configDb.IdentityResources.AnyAsync(resource => resource.Name == "openid"))
            {
                configDb.IdentityResources.Add(new IdentityResource("openid", new[] { "sub" }).ToEntity());
                configDb.IdentityResources.Add(new IdentityResource("profile", new[] { "name" }).ToEntity());
                await configDb.SaveChangesAsync();
            }
        });
    }

    private async Task<AuditLogEntry> GetSingleAuditEntryAsync(string action, string targetId)
    {
        AuditLogEntry? found = null;
        await _factory.RunInScopeAsync(async sp =>
        {
            ApplicationDbContext db = sp.GetRequiredService<ApplicationDbContext>();
            found = db.AuditLogEntries.Single(e =>
                e.Category == AuditCategory.Client && e.Action == action && e.TargetId == targetId);
            await Task.CompletedTask;
        });
        return found!;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Should_AuditTheTargetAsACreation_When_CloningAClient(bool targetExists)
    {
        string source = $"source-{Guid.NewGuid():N}";
        string target = $"clone-{Guid.NewGuid():N}";
        await SeedIdentityScopesAsync();
        await SeedAsync(MakeClient(source, "Source"));
        if (targetExists)
            await SeedAsync(MakeClient(target, "Existing"));

        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IClientCreateService>();
            var result = await service.CloneClientAsync(source, new ClientCreateInputModel
            {
                ClientId = target,
                ClientName = "Clone"
            });
            Assert.Equal(!targetExists, result.Success);
        });

        var entry = await GetSingleAuditEntryAsync(AuditAction.Create, target);
        Assert.Equal(targetExists ? AuditOutcome.Denied : AuditOutcome.Succeeded, entry.Outcome);
        Assert.Equal(targetExists ? AuditReasonCode.NameCollision : AuditReasonCode.Succeeded, entry.ReasonCode);
    }

    [Fact]
    public async Task Should_KeepGeneratedSecretsOutOfAudit_When_CreatingAndCloning()
    {
        string source = $"secret-source-{Guid.NewGuid():N}";
        string clone = $"secret-clone-{Guid.NewGuid():N}";
        string?[] secrets = new string?[2];

        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IClientCreateService>();
            var created = await service.CreateClientAsync(new ClientCreateInputModel
            {
                ClientId = source,
                ClientName = "Secret Source",
                SelectedPreset = "m2m",
                RequireClientSecret = true,
                GrantTypes = ["client_credentials"]
            });
            var cloned = await service.CloneClientAsync(source, new ClientCreateInputModel
            {
                ClientId = clone,
                ClientName = "Secret Clone"
            });
            secrets = [created.PlaintextSecret, cloned.PlaintextSecret];
        });

        Assert.All(secrets, secret => Assert.False(string.IsNullOrEmpty(secret)));
        Assert.NotEqual(secrets[0], secrets[1]);
        AuditLogEntry createEntry = await GetSingleAuditEntryAsync(AuditAction.Create, source);
        AuditLogEntry cloneEntry = await GetSingleAuditEntryAsync(AuditAction.Create, clone);
        Assert.Equal("Created client 'Secret Source'", createEntry.Details);
        Assert.Equal($"Cloned client 'Secret Clone' from '{source}'", cloneEntry.Details);
        foreach (AuditLogEntry entry in new[] { createEntry, cloneEntry })
        {
            Assert.Equal(AuditOutcome.Succeeded, entry.Outcome);
            foreach (string secret in secrets.OfType<string>())
            {
                Assert.DoesNotContain(secret, entry.Details ?? string.Empty, StringComparison.Ordinal);
                Assert.DoesNotContain(secret, entry.OldValuesJson ?? string.Empty, StringComparison.Ordinal);
                Assert.DoesNotContain(secret, entry.NewValuesJson ?? string.Empty, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public async Task Should_AuditDeniedValidation_When_CreateInputIsInvalid()
    {
        string clientId = $"invalid-audit-{Guid.NewGuid():N}";

        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IClientCreateService>();
            var result = await service.CreateClientAsync(new ClientCreateInputModel
            {
                ClientId = $" {clientId} ",
                ClientName = "  ",
                RedirectUris = ["not-a-url"]
            });
            Assert.Equal(AdminMutationStatus.ValidationFailed, result.Status);
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.Create, clientId);
        Assert.Equal(AuditOutcome.Denied, entry.Outcome);
        Assert.Equal(AuditReasonCode.ValidationFailed, entry.ReasonCode);
        Assert.Equal(string.Empty, entry.TargetName);
        Assert.Equal("Client creation validation failed.", entry.Details);
    }

    [Fact]
    public async Task CreateClientAsync_DuplicateClientId_WritesDeniedAuditEvent()
    {
        string clientId = $"client-audit-dup-{Guid.NewGuid():N}";
        await SeedAsync(MakeClient(clientId, "Existing Client"));

        var input = new ClientCreateInputModel
        {
            ClientId = clientId,
            ClientName = "Duplicate Attempt",
            RequirePkce = true,
            RequireClientSecret = false
        };

        await _factory.RunInScopeAsync(async sp =>
        {
            IClientCreateService service = sp.GetRequiredService<IClientCreateService>();
            ClientCreateResult result = await service.CreateClientAsync(input);
            Assert.False(result.Success);
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.Create, clientId);
        Assert.Equal(AuditOutcome.Denied, entry.Outcome);
        Assert.Equal(AuditReasonCode.NameCollision, entry.ReasonCode);
    }

    [Fact]
    public async Task CreateClientAsync_ValidInput_WritesSucceededAuditEvent()
    {
        await SeedIdentityScopesAsync();
        string clientId = $"client-audit-create-{Guid.NewGuid():N}";
        var input = new ClientCreateInputModel
        {
            ClientId = clientId,
            ClientName = "New Client",
            RequirePkce = true,
            RequireClientSecret = false,
            GrantTypes = new List<string> { "authorization_code" },
            RedirectUris = new List<string> { "https://localhost:5001/signin-oidc" },
            AllowedScopes = new List<string> { "openid", "profile" }
        };

        await _factory.RunInScopeAsync(async sp =>
        {
            IClientCreateService service = sp.GetRequiredService<IClientCreateService>();
            ClientCreateResult result = await service.CreateClientAsync(input);
            Assert.True(result.Success);
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.Create, clientId);
        Assert.Equal(AuditOutcome.Succeeded, entry.Outcome);
    }

    [Fact]
    public async Task DeleteClientAsync_EnabledClient_WritesDeniedAuditEventWithClientEnabledReason()
    {
        string clientId = $"client-audit-delete-enabled-{Guid.NewGuid():N}";
        await SeedAsync(MakeClient(clientId, "Enabled Client"));

        await _factory.RunInScopeAsync(async sp =>
        {
            ClientDetailsService service = sp.GetRequiredService<ClientDetailsService>();
            ClientDeleteResult result = await service.DeleteClientAsync(ClientId.Create(clientId));
            Assert.False(result.Success);
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.Delete, clientId);
        Assert.Equal(AuditOutcome.Denied, entry.Outcome);
        Assert.Equal(AuditReasonCode.ClientEnabled, entry.ReasonCode);
    }

    [Fact]
    public async Task DeleteClientAsync_ClientNotFound_WritesDeniedAuditEvent()
    {
        string clientId = $"client-audit-delete-missing-{Guid.NewGuid():N}";

        await _factory.RunInScopeAsync(async sp =>
        {
            ClientDetailsService service = sp.GetRequiredService<ClientDetailsService>();
            ClientDeleteResult result = await service.DeleteClientAsync(ClientId.Create(clientId));
            Assert.False(result.Success);
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.Delete, clientId);
        Assert.Equal(AuditOutcome.Denied, entry.Outcome);
        Assert.Equal(AuditReasonCode.NotFound, entry.ReasonCode);
    }

    [Fact]
    public async Task ToggleClientStatusAsync_ClientNotFound_WritesDeniedAuditEvent()
    {
        string clientId = $"client-audit-toggle-missing-{Guid.NewGuid():N}";

        await _factory.RunInScopeAsync(async sp =>
        {
            ClientDetailsService service = sp.GetRequiredService<ClientDetailsService>();
            bool result = await service.ToggleClientStatusAsync(ClientId.Create(clientId));
            Assert.False(result);
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.SetEnabled, clientId);
        Assert.Equal(AuditOutcome.Denied, entry.Outcome);
        Assert.Equal(AuditReasonCode.NotFound, entry.ReasonCode);
    }

    [Fact]
    public async Task ToggleClientStatusAsync_ExistingClient_WritesSucceededAuditEvent()
    {
        string clientId = $"client-audit-toggle-{Guid.NewGuid():N}";
        await SeedAsync(MakeClient(clientId, "Toggle Client"));

        await _factory.RunInScopeAsync(async sp =>
        {
            ClientDetailsService service = sp.GetRequiredService<ClientDetailsService>();
            bool result = await service.ToggleClientStatusAsync(ClientId.Create(clientId));
            Assert.True(result);
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.SetEnabled, clientId);
        Assert.Equal(AuditOutcome.Succeeded, entry.Outcome);
    }

    [Fact]
    public async Task
        RevokeClientSecretAsync_LastUsableSecretOnConfidentialClient_WritesDeniedAuditEventWithLastUsableSecretReason()
    {
        string clientId = $"client-audit-lastsecret-{Guid.NewGuid():N}";
        await SeedAsync(MakeClient(clientId, "Confidential Client"));

        int secretId = 0;
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext configDb = sp.GetRequiredService<ConfigurationDbContext>();
            Duende.IdentityServer.EntityFramework.Entities.Client entity =
                configDb.Clients.Include(c => c.ClientSecrets).Single(c => c.ClientId == clientId);
            secretId = entity.ClientSecrets.Single().Id;
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            ClientDetailsService service = sp.GetRequiredService<ClientDetailsService>();
            ClientSecretRevokeResult
                result = await service.RevokeClientSecretAsync(ClientId.Create(clientId), secretId);
            Assert.False(result.Success);
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.RevokeSecret, clientId);
        Assert.Equal(AuditOutcome.Denied, entry.Outcome);
        Assert.Equal(AuditReasonCode.LastUsableSecret, entry.ReasonCode);
    }

    [Fact]
    public async Task ToggleClientStatusAsync_UnexpectedPersistenceFailure_WritesFailedAuditEventAndRethrows()
    {
        string clientId = $"client-audit-failure-{Guid.NewGuid():N}";

        await Assert.ThrowsAnyAsync<Exception>(() => _factory.RunInScopeAsync(async sp =>
        {
            ClientDetailsService service = sp.GetRequiredService<ClientDetailsService>();
            await sp.GetRequiredService<ConfigurationDbContext>().DisposeAsync();
            await service.ToggleClientStatusAsync(ClientId.Create(clientId));
        }));

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.SetEnabled, clientId);
        Assert.Equal(AuditOutcome.Failed, entry.Outcome);
        Assert.Equal(AuditReasonCode.PersistenceFailure, entry.ReasonCode);
    }
}
