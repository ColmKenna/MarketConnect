using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Entities;
using MarketConnect.Admin.Tests.Infrastructure;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Services.AuditLogs;
using MarketConnect.Admin.Services.IdentityResources;
using MarketConnect.Admin.Services.Scopes;
using MarketConnect.Admin.Services.Validation;
using Microsoft.Extensions.DependencyInjection;

namespace MarketConnect.Admin.Tests.IdentityResources;

/// <summary>
///     Verifies TASK-04 audit coverage for <see cref="IdentityResourceEditorService" /> (previously
///     success-only) and <see cref="IdentityResourceListService.DeleteIdentityResourceAsync" />
///     (previously had no <see cref="IAuditWriter" /> dependency at all - a named plan gap).
/// </summary>
public class IdentityResourceAuditCoverageTests : IClassFixture<AdminWebFactory>
{
    private readonly AdminWebFactory _factory;

    public IdentityResourceAuditCoverageTests(AdminWebFactory factory)
    {
        _factory = factory;
    }

    private async Task SeedAsync(IdentityResource resource)
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext configDb = sp.GetRequiredService<ConfigurationDbContext>();
            configDb.IdentityResources.Add(resource);
            await configDb.SaveChangesAsync();
        });
    }

    private async Task<AuditLogEntry> GetSingleAuditEntryAsync(string action, string targetId)
    {
        AuditLogEntry? found = null;
        await _factory.RunInScopeAsync(async sp =>
        {
            ApplicationDbContext db = sp.GetRequiredService<ApplicationDbContext>();
            found = db.AuditLogEntries.Single(e =>
                e.Category == AuditCategory.IdentityResource && e.Action == action && e.TargetId == targetId);
            await Task.CompletedTask;
        });
        return found!;
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("resource")]
    [InlineData("scope")]
    public async Task Should_ReturnUnkeyedDenialAndAuditIt_When_CreateNameIsRejected(string reason)
    {
        string name = reason == "invalid" ? $"bad name {Guid.NewGuid():N}" : $"taken-{Guid.NewGuid():N}";
        if (reason == "resource")
            await SeedAsync(new IdentityResource { Name = name, Enabled = true });
        if (reason == "scope")
            await _factory.RunInScopeAsync(async sp =>
            {
                ConfigurationDbContext configDb = sp.GetRequiredService<ConfigurationDbContext>();
                configDb.ApiScopes.Add(new ApiScope { Name = name });
                await configDb.SaveChangesAsync();
            });
        (AdminMutationStatus status, string message, AuditReasonCode auditReason) = reason switch
        {
            "invalid" => (AdminMutationStatus.ValidationFailed,
                "Resource name contains invalid characters. Spaces are not allowed.", AuditReasonCode.ValidationFailed),
            "resource" => (AdminMutationStatus.Conflict, "An identity resource with this name already exists.",
                AuditReasonCode.NameCollision),
            _ => (AdminMutationStatus.Conflict, "An API scope with this name already exists.", AuditReasonCode.NameCollision)
        };

        await _factory.RunInScopeAsync(async sp =>
        {
            IIdentityResourceEditorService service = sp.GetRequiredService<IIdentityResourceEditorService>();
            AdminMutationResult result = await service.CreateAsync(
                new CreateIdentityResourceCommand(ScopeName.Create(name), "Shown name", null, true, false, false, true,
                    ["email"]));

            Assert.Equal(status, result.Status);
            Assert.Equal(message, Assert.Single(result.Errors[string.Empty]));
            ConfigurationDbContext configDb = sp.GetRequiredService<ConfigurationDbContext>();
            Assert.Equal(reason == "resource" ? 1 : 0, configDb.IdentityResources.Count(r => r.Name == name));
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.Create, name);
        Assert.Equal(AuditOutcome.Denied, entry.Outcome);
        Assert.Equal((string)auditReason, entry.ReasonCode);
        Assert.Equal("Shown name", entry.TargetName);
        Assert.Equal(message, entry.Details);
    }

    [Fact]
    public async Task Should_WriteOneFailedAuditAndRethrow_When_DuplicateClaimsBreakTheSave()
    {
        string name = $"dup-claims-{Guid.NewGuid():N}";

        await _factory.RunInScopeAsync(async sp =>
        {
            IIdentityResourceEditorService service = sp.GetRequiredService<IIdentityResourceEditorService>();
            await Assert.ThrowsAsync<Microsoft.EntityFrameworkCore.DbUpdateException>(() =>
                service.CreateAsync(new CreateIdentityResourceCommand(ScopeName.Create(name), null, null, true, false,
                    false, true, ["email", "email"])));
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.Create, name);
        Assert.Equal(AuditOutcome.Failed, entry.Outcome);
        Assert.Equal(AuditReasonCode.PersistenceFailure, entry.ReasonCode);
        Assert.Equal(name, entry.TargetName);
        Assert.Equal("Unexpected error (DbUpdateException)", entry.Details);
    }

    [Fact]
    public async Task Should_CreateWithoutClaims_When_CreateCommandReceivesNullClaims()
    {
        string name = $"no-claims-{Guid.NewGuid():N}";

        await _factory.RunInScopeAsync(async sp =>
        {
            IIdentityResourceEditorService service = sp.GetRequiredService<IIdentityResourceEditorService>();
            Assert.True((await service.CreateAsync(
                new CreateIdentityResourceCommand(ScopeName.Create(name), null, null, true, false, false, true, null!)))
                .Succeeded);
            IdentityResourceEditorModel? saved = await service.GetForEditAsync(ScopeName.Create(name));
            Assert.NotNull(saved);
            Assert.Empty(saved.UserClaims);
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.Create, name);
        Assert.Equal(AuditOutcome.Succeeded, entry.Outcome);
        Assert.Equal(name, entry.TargetName);
        Assert.Equal($"Created Identity Resource '{name}'", entry.Details);
    }

    [Fact]
    public async Task DeleteIdentityResourceAsync_ProtectedName_WritesDeniedAuditEvent()
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            IIdentityResourceListService service = sp.GetRequiredService<IIdentityResourceListService>();
            IdentityResourceDeleteResult result =
                await service.DeleteIdentityResourceAsync(BuiltInIdentityResourcePolicy.OpenIdResourceName);
            Assert.Equal(IdentityResourceDeleteResult.Blocked, result);
        });

        AuditLogEntry entry =
            await GetSingleAuditEntryAsync(AuditAction.Delete, BuiltInIdentityResourcePolicy.OpenIdResourceName);
        Assert.Equal(AuditOutcome.Denied, entry.Outcome);
        Assert.Equal(AuditReasonCode.ProtectedResource, entry.ReasonCode);
    }

    [Fact]
    public async Task DeleteIdentityResourceAsync_NonEditableResource_WritesDeniedAuditEvent()
    {
        string name = $"idres-audit-noneditable-{Guid.NewGuid():N}";
        await SeedAsync(new IdentityResource
        {
            Name = name,
            DisplayName = "Non-editable",
            Enabled = true,
            NonEditable = true,
            UserClaims = new List<IdentityResourceClaim>()
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            IIdentityResourceListService service = sp.GetRequiredService<IIdentityResourceListService>();
            IdentityResourceDeleteResult result = await service.DeleteIdentityResourceAsync(name);
            Assert.Equal(IdentityResourceDeleteResult.Blocked, result);
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.Delete, name);
        Assert.Equal(AuditOutcome.Denied, entry.Outcome);
        Assert.Equal(AuditReasonCode.ProtectedResource, entry.ReasonCode);
    }

    [Fact]
    public async Task DeleteIdentityResourceAsync_ResourceNotFound_WritesDeniedAuditEvent()
    {
        string name = $"idres-audit-delete-missing-{Guid.NewGuid():N}";

        await _factory.RunInScopeAsync(async sp =>
        {
            IIdentityResourceListService service = sp.GetRequiredService<IIdentityResourceListService>();
            IdentityResourceDeleteResult result = await service.DeleteIdentityResourceAsync(name);
            Assert.Equal(IdentityResourceDeleteResult.NotFound, result);
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.Delete, name);
        Assert.Equal(AuditOutcome.Denied, entry.Outcome);
        Assert.Equal(AuditReasonCode.NotFound, entry.ReasonCode);
    }

    [Fact]
    public async Task DeleteIdentityResourceAsync_EditableResourceExists_WritesSucceededAuditEvent()
    {
        string name = $"idres-audit-delete-{Guid.NewGuid():N}";
        await SeedAsync(new IdentityResource
        {
            Name = name,
            DisplayName = "Delete Me",
            Enabled = true,
            UserClaims = new List<IdentityResourceClaim>()
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            IIdentityResourceListService service = sp.GetRequiredService<IIdentityResourceListService>();
            IdentityResourceDeleteResult result = await service.DeleteIdentityResourceAsync(name);
            Assert.Equal(IdentityResourceDeleteResult.Deleted, result);
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.Delete, name);
        Assert.Equal(AuditOutcome.Succeeded, entry.Outcome);
    }

    [Fact]
    public async Task CreateAsync_ProtectedName_WritesDeniedAuditEvent()
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            IIdentityResourceEditorService service = sp.GetRequiredService<IIdentityResourceEditorService>();
            AdminMutationResult result = await service.CreateAsync(
                new CreateIdentityResourceCommand(
                    ScopeName.Create(BuiltInIdentityResourcePolicy.OpenIdResourceName), "OpenId", null,
                    true, true, false, true,
                    new List<string>()));
            Assert.False(result.Succeeded);
        });

        AuditLogEntry entry =
            await GetSingleAuditEntryAsync(AuditAction.Create, BuiltInIdentityResourcePolicy.OpenIdResourceName);
        Assert.Equal(AuditOutcome.Denied, entry.Outcome);
        Assert.Equal(AuditReasonCode.ProtectedResource, entry.ReasonCode);
    }

    [Fact]
    public async Task CreateAsync_ValidInput_WritesSucceededAuditEvent()
    {
        string name = $"idres-audit-create-{Guid.NewGuid():N}";

        await _factory.RunInScopeAsync(async sp =>
        {
            IIdentityResourceEditorService service = sp.GetRequiredService<IIdentityResourceEditorService>();
            AdminMutationResult result = await service.CreateAsync(
                new CreateIdentityResourceCommand(
                    ScopeName.Create(name), "New Resource", null,
                    true, false, false, true,
                    new List<string>()));
            Assert.True(result.Succeeded);
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.Create, name);
        Assert.Equal(AuditOutcome.Succeeded, entry.Outcome);
    }

    [Fact]
    public async Task UpdateBasicsAsync_ResourceNotFound_WritesDeniedAuditEvent()
    {
        string name = $"idres-audit-update-missing-{Guid.NewGuid():N}";

        await _factory.RunInScopeAsync(async sp =>
        {
            IIdentityResourceEditorService service = sp.GetRequiredService<IIdentityResourceEditorService>();
            IdentityResourceEditResult result = await service.UpdateBasicsAsync(
                new UpdateIdentityResourceBasicsCommand(
                    ScopeName.Create(name), "New Display", null,
                    true, false, false, true));
            Assert.Equal(IdentityResourceEditOutcome.NotFound, result.Outcome);
        });

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.Update, name);
        Assert.Equal(AuditOutcome.Denied, entry.Outcome);
        Assert.Equal(AuditReasonCode.NotFound, entry.ReasonCode);
    }

    [Fact]
    public async Task UpdateBasicsAsync_UnexpectedPersistenceFailure_WritesFailedAuditEventAndRethrows()
    {
        string name = $"idres-audit-failure-{Guid.NewGuid():N}";

        await Assert.ThrowsAnyAsync<Exception>(() => _factory.RunInScopeAsync(async sp =>
        {
            IIdentityResourceEditorService service = sp.GetRequiredService<IIdentityResourceEditorService>();
            await sp.GetRequiredService<ConfigurationDbContext>().DisposeAsync();
            await service.UpdateBasicsAsync(
                new UpdateIdentityResourceBasicsCommand(
                    ScopeName.Create(name), "Display", null,
                    true, false, false, true));
        }));

        AuditLogEntry entry = await GetSingleAuditEntryAsync(AuditAction.Update, name);
        Assert.Equal(AuditOutcome.Failed, entry.Outcome);
        Assert.Equal(AuditReasonCode.PersistenceFailure, entry.ReasonCode);
    }
}