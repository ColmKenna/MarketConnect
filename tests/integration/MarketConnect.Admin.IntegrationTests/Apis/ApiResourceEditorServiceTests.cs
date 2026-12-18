using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Entities;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Tests.Infrastructure;
using MarketConnect.Admin.Services.Apis;
using MarketConnect.Admin.Services.AuditLogs;
using MarketConnect.Admin.Services.Scopes;
using MarketConnect.Admin.Services.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MarketConnect.Admin.Tests.Apis;

/// <summary>
///     Exercises <see cref="ApiResourceEditorService" /> against a real (SQLite in-memory)
///     <see cref="ConfigurationDbContext" /> resolved from the shared <see cref="AdminWebFactory" /> DI container.
/// </summary>
public class ApiResourceEditorServiceTests : IClassFixture<AdminWebFactory>
{
    private readonly AdminWebFactory _factory;

    public ApiResourceEditorServiceTests(AdminWebFactory factory)
    {
        _factory = factory;
    }

    private async Task SeedApiResourceAsync(ApiResource resource)
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext configDb = sp.GetRequiredService<ConfigurationDbContext>();
            configDb.ApiResources.Add(resource);
            await configDb.SaveChangesAsync();
        });
    }

    // ---------- GetForEditAsync ----------

    [Fact]
    public async Task RemoveClaimPersistsOnlyTheRequestedRemoval()
    {
        string resource = $"api-{Guid.NewGuid():N}";
        await SeedApiResourceAsync(new ApiResource
        {
            Name = resource, UserClaims = [new() { Type = "department" }, new() { Type = "region" }]
        });
        using (var scope = _factory.Services.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IApiResourceEditorService>();
            var result = await service.RemoveClaimAsync(ScopeName.Create(resource), ClaimType.Create("region"));
            Assert.True(result.Succeeded);
        }

        using var check = _factory.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<ConfigurationDbContext>();
        var claims = await db.ApiResources.Where(x => x.Name == resource)
            .SelectMany(x => x.UserClaims).Select(x => x.Type).ToListAsync();
        Assert.Equal("department", Assert.Single(claims));
    }

    [Theory]
    [InlineData("ApiScopes.Name", true)]
    [InlineData("Unrelated.Name", false)]
    public async Task OnlyKnownUniqueConstraintsBecomeConflicts(string constraint, bool recognized)
    {
        string resource = $"api-{Guid.NewGuid():N}";
        await SeedApiResourceAsync(new ApiResource { Name = resource });
        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IApiResourceEditorService>();
        var db = scope.ServiceProvider.GetRequiredService<ConfigurationDbContext>();
        db.SavingChanges += (_, _) => throw new DbUpdateException($"UNIQUE constraint failed: {constraint}");
        var command = new CreateApiResourceScopeCommand(ScopeName.Create(resource), $"scope-{Guid.NewGuid():N}", "Read");
        if (recognized)
            Assert.Equal(AdminMutationStatus.Conflict, (await service.CreateScopeAsync(command)).Status);
        else
            await Assert.ThrowsAsync<DbUpdateException>(() => service.CreateScopeAsync(command));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Should_ReportBothScopeFieldsWithoutAttaching_When_NameAndDisplayAreInvalid(bool illegalName)
    {
        string resource = $"api-{Guid.NewGuid():N}";
        string scope = illegalName ? "bad name" : new string('s', ValidationConstants.MaxScopeNameLength + 1);
        await SeedApiResourceAsync(new ApiResource { Name = resource, Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IApiResourceEditorService>();
            var result = await service.CreateScopeAsync(new CreateApiResourceScopeCommand(
                ScopeName.Create(resource), scope, new string('d', ValidationConstants.MaxDisplayNameLength + 1)));

            Assert.Equal(AdminMutationStatus.ValidationFailed, result.Status);
            Assert.Equal(["CreateScope.ScopeName", "CreateScope.DisplayName"], result.Errors.Keys);
            Assert.Equal(illegalName ? "Scope name contains invalid characters." : "Scope name cannot exceed 200 characters.",
                Assert.Single(result.Errors["CreateScope.ScopeName"]));
            Assert.DoesNotContain(scope, await service.GetAllApiScopeNamesAsync());
            Assert.Empty((await service.GetForEditAsync(ScopeName.Create(resource)))!.Scopes);
        });
    }

    [Fact]
    public async Task Should_RollBackScopeAndAttachment_When_SaveFailsAfterWriting()
    {
        string resource = $"api-{Guid.NewGuid():N}";
        string scope = $"scope-{Guid.NewGuid():N}";
        await SeedApiResourceAsync(new ApiResource { Name = resource, Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IApiResourceEditorService>();
            var db = sp.GetRequiredService<ConfigurationDbContext>();
            db.SavedChanges += (_, _) => throw new InvalidOperationException("Simulated failure before commit");

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateScopeAsync(
                new CreateApiResourceScopeCommand(ScopeName.Create(resource), scope, null)));
            Assert.Equal("Simulated failure before commit", error.Message);
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IApiResourceEditorService>();
            Assert.DoesNotContain(scope, await service.GetAllApiScopeNamesAsync());
            Assert.Empty((await service.GetForEditAsync(ScopeName.Create(resource)))!.Scopes);
        });
    }

    [Fact]
    public async Task Should_AttachScopeAtMaximumLengths_When_SurroundingSpacesAreTrimmed()
    {
        string resource = $"api-{Guid.NewGuid():N}";
        string scope = Guid.NewGuid().ToString("N").PadRight(ValidationConstants.MaxScopeNameLength, 's');
        string display = new('d', ValidationConstants.MaxDisplayNameLength);
        await SeedApiResourceAsync(new ApiResource { Name = resource, Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IApiResourceEditorService>();
            var result = await service.CreateScopeAsync(
                new CreateApiResourceScopeCommand(ScopeName.Create(resource), $" {scope} ", $" {display} "));
            Assert.True(result.Succeeded, result.ErrorMessage);
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<ConfigurationDbContext>();
            Assert.Equal(display, await db.ApiScopes.Where(s => s.Name == scope).Select(s => s.DisplayName).SingleAsync());
            var service = sp.GetRequiredService<IApiResourceEditorService>();
            Assert.Equal(scope, Assert.Single((await service.GetForEditAsync(ScopeName.Create(resource)))!.Scopes));
        });
    }

    [Fact]
    public async Task Should_CheckCharactersBeforeLengthOnCreateButLengthFirstOnAttach_When_ScopeNameBreaksBoth()
    {
        string resource = $"api-{Guid.NewGuid():N}";
        string both = "bad name " + new string('s', ValidationConstants.MaxScopeNameLength);
        await SeedApiResourceAsync(new ApiResource { Name = resource, Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IApiResourceEditorService>();
            AdminMutationResult created = await service.CreateScopeAsync(
                new CreateApiResourceScopeCommand(ScopeName.Create(resource), both, null));
            AdminMutationResult attached = await service.AttachScopeAsync(ScopeName.Create(resource), ScopeName.Create(both));

            Assert.Equal("Scope name contains invalid characters.", Assert.Single(created.Errors["CreateScope.ScopeName"]));
            KeyValuePair<string, string[]> attachError = Assert.Single(attached.Errors);
            Assert.Equal("AttachScope.ScopeName", attachError.Key);
            Assert.Equal($"Scope name cannot exceed {ValidationConstants.MaxNameLength} characters.",
                Assert.Single(attachError.Value));
            Assert.Empty((await service.GetForEditAsync(ScopeName.Create(resource)))!.Scopes);
        });
    }

    [Fact]
    public async Task Should_DenyAndAuditWithoutLinking_When_AttachingAScopeThatDoesNotExist()
    {
        string resource = $"api-{Guid.NewGuid():N}";
        string scope = $"missing-{Guid.NewGuid():N}";
        await SeedApiResourceAsync(new ApiResource { Name = resource, Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IApiResourceEditorService>();
            AdminMutationResult result = await service.AttachScopeAsync(ScopeName.Create(resource), ScopeName.Create(scope));

            Assert.Equal(AdminMutationStatus.NotFound, result.Status);
            Assert.Empty((await service.GetForEditAsync(ScopeName.Create(resource)))!.Scopes);
        });

        AuditLogEntry entry = await SingleAuditAsync(AuditAction.AttachScope, resource);
        Assert.Equal((AuditOutcome.Denied, (string)AuditReasonCode.NotFound, $"API Scope '{scope}' was not found."),
            (entry.Outcome, entry.ReasonCode, entry.Details));
    }

    [Theory]
    [InlineData("scope")]
    [InlineData("identity")]
    public async Task Should_ReturnFieldConflictAndAudit_When_CreatedScopeNameIsAlreadyUsed(string owner)
    {
        string resource = $"api-{Guid.NewGuid():N}";
        string name = $"taken-{Guid.NewGuid():N}";
        await SeedApiResourceAsync(new ApiResource { Name = resource, Enabled = true });
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            if (owner == "scope")
                db.ApiScopes.Add(new ApiScope { Name = name, DisplayName = "Original" });
            else
                db.IdentityResources.Add(new IdentityResource { Name = name });
            await db.SaveChangesAsync();
        });
        string message = $"A scope or identity resource named '{name}' already exists.";

        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IApiResourceEditorService>();
            AdminMutationResult result = await service.CreateScopeAsync(
                new CreateApiResourceScopeCommand(ScopeName.Create(resource), name, "Replacement"));

            Assert.Equal(AdminMutationStatus.Conflict, result.Status);
            Assert.Equal(message, Assert.Single(result.Errors["CreateScope.ScopeName"]));
            Assert.Empty((await service.GetForEditAsync(ScopeName.Create(resource)))!.Scopes);
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            Assert.Equal(owner == "scope" ? "Original" : null,
                await db.ApiScopes.Where(s => s.Name == name).Select(s => s.DisplayName).SingleOrDefaultAsync());
        });

        AuditLogEntry entry = await SingleAuditAsync(AuditAction.CreateScope, resource);
        Assert.Equal((AuditOutcome.Denied, (string)AuditReasonCode.NameCollision, message),
            (entry.Outcome, entry.ReasonCode, entry.Details));
    }

    [Fact]
    public async Task Should_AuditCreationOnTheResource_When_ScopeIsCreatedAndAttached()
    {
        string resource = $"api-{Guid.NewGuid():N}";
        string scope = $"scope-{Guid.NewGuid():N}";
        await SeedApiResourceAsync(new ApiResource { Name = resource, Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            var service = sp.GetRequiredService<IApiResourceEditorService>();
            Assert.True((await service.CreateScopeAsync(
                new CreateApiResourceScopeCommand(ScopeName.Create(resource), scope, "   "))).Succeeded);
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            var saved = await db.ApiScopes.AsNoTracking().SingleAsync(s => s.Name == scope);
            Assert.Null(saved.DisplayName);
            Assert.True(saved.Enabled);
        });

        AuditLogEntry entry = await SingleAuditAsync(AuditAction.CreateScope, resource);
        Assert.Equal((AuditOutcome.Succeeded, $"Created and attached new scope '{scope}' to API Resource"),
            (entry.Outcome, entry.Details));
    }

    private async Task<AuditLogEntry> SingleAuditAsync(string action, string targetId)
    {
        AuditLogEntry? found = null;
        await _factory.RunInScopeAsync(async sp =>
        {
            ApplicationDbContext db = sp.GetRequiredService<ApplicationDbContext>();
            found = await db.AuditLogEntries.AsNoTracking().SingleAsync(e =>
                e.Category == AuditCategory.ApiResource && e.Action == action && e.TargetId == targetId);
        });
        return found!;
    }

    [Fact]
    public async Task GetForEditAsync_ResourceExists_ReturnsPopulatedModel()
    {
        string tag = Guid.NewGuid().ToString("N");
        string name = $"{tag}-api";
        await SeedApiResourceAsync(new ApiResource
        {
            Name = name,
            DisplayName = "Display",
            Description = "Desc",
            Enabled = true
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            ApiResourceEditorModel? editor = await service.GetForEditAsync(ScopeName.Create(name));

            Assert.NotNull(editor);
            Assert.False(editor!.IsNew);
            Assert.Equal(name, editor.Name);
            Assert.Equal("Display", editor.DisplayName);
            Assert.True(editor.Enabled);
        });
    }

    [Fact]
    public async Task GetForEditAsync_ResourceDoesNotExist_ReturnsNull()
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            ApiResourceEditorModel? editor =
                await service.GetForEditAsync(ScopeName.Create(Guid.NewGuid().ToString("N")));

            Assert.Null(editor);
        });
    }

    // ---------- SaveBasicsAsync ----------

    [Fact]
    public async Task SaveBasicsAsync_OriginalNameNull_CreatesNewApiResource()
    {
        string tag = Guid.NewGuid().ToString("N");
        string name = $"{tag}-new";

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            SaveApiResourceBasicsResult result =
                await service.SaveBasicsAsync(new SaveApiResourceBasicsCommand(null, ScopeName.Create(name), "Display",
                    "Desc"));

            Assert.True(result.Succeeded);
            ApiResourceEditorModel? editor = await service.GetForEditAsync(ScopeName.Create(name));
            Assert.NotNull(editor);
            Assert.True(editor!.Enabled);
        });
    }

    [Fact]
    public async Task SaveBasicsAsync_ExistingResourceRenamed_UpdatesNameAndFields()
    {
        string tag = Guid.NewGuid().ToString("N");
        string originalName = $"{tag}-original";
        string newName = $"{tag}-renamed";
        await SeedApiResourceAsync(new ApiResource { Name = originalName, Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            SaveApiResourceBasicsResult result = await service.SaveBasicsAsync(
                new SaveApiResourceBasicsCommand(ScopeName.Create(originalName), ScopeName.Create(newName),
                    "New Display", "New Desc"));

            Assert.True(result.Succeeded);
            Assert.Null(await service.GetForEditAsync(ScopeName.Create(originalName)));
            ApiResourceEditorModel? renamed = await service.GetForEditAsync(ScopeName.Create(newName));
            Assert.NotNull(renamed);
            Assert.Equal("New Display", renamed!.DisplayName);
        });
    }

    [Fact]
    public async Task SaveBasicsAsync_ExistingResourceSameName_UpdatesFieldsWithoutCollision()
    {
        string tag = Guid.NewGuid().ToString("N");
        string name = $"{tag}-unchanged-name";
        await SeedApiResourceAsync(new ApiResource
        {
            Name = name,
            DisplayName = "Old Display",
            Description = "Old Desc",
            Enabled = true
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            SaveApiResourceBasicsResult result = await service.SaveBasicsAsync(
                new SaveApiResourceBasicsCommand(ScopeName.Create(name), ScopeName.Create(name), "Updated Display",
                    "Updated Desc"));

            Assert.True(result.Succeeded);
            ApiResourceEditorModel? updated = await service.GetForEditAsync(ScopeName.Create(name));
            Assert.NotNull(updated);
            Assert.Equal("Updated Display", updated!.DisplayName);
            Assert.Equal("Updated Desc", updated.Description);
        });
    }

    [Fact]
    public async Task SaveBasicsAsync_CreateCollision_ReturnsConflict()
    {
        string tag = Guid.NewGuid().ToString("N");
        string existingName = $"{tag}-existing";
        await SeedApiResourceAsync(new ApiResource { Name = existingName, DisplayName = "Original", Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            SaveApiResourceBasicsResult result = await service.SaveBasicsAsync(
                new SaveApiResourceBasicsCommand(null, ScopeName.Create(existingName), "Duplicate", "Desc"));

            Assert.Equal(AdminMutationStatus.Conflict, result.Status);
            Assert.True(result.Errors.ContainsKey("Basics.Name"));
            Assert.Contains(result.Errors["Basics.Name"],
                msg => msg.Contains($"An API resource named '{existingName}' already exists."));

            ApiResourceEditorModel? editor = await service.GetForEditAsync(ScopeName.Create(existingName));
            Assert.NotNull(editor);
            Assert.Equal("Original", editor!.DisplayName);
        });
    }

    [Fact]
    public async Task SaveBasicsAsync_NameCollidesWithAnotherResource_ReturnsNameCollision()
    {
        string tag = Guid.NewGuid().ToString("N");
        string existingName = $"{tag}-existing";
        string otherName = $"{tag}-other";
        await SeedApiResourceAsync(new ApiResource { Name = existingName, Enabled = true });
        await SeedApiResourceAsync(new ApiResource { Name = otherName, Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            SaveApiResourceBasicsResult result = await service.SaveBasicsAsync(
                new SaveApiResourceBasicsCommand(ScopeName.Create(otherName), ScopeName.Create(existingName), null,
                    null));

            Assert.Equal(AdminMutationStatus.Conflict, result.Status);
            Assert.True(result.Errors.ContainsKey("Basics.Name"));
            Assert.Contains(result.Errors["Basics.Name"],
                msg => msg.Contains($"An API resource named '{existingName}' already exists."));
        });
    }

    [Fact]
    public async Task SaveBasicsAsync_OriginalNameDoesNotExist_ReturnsNotFound()
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            SaveApiResourceBasicsResult result = await service.SaveBasicsAsync(
                new SaveApiResourceBasicsCommand(ScopeName.Create(Guid.NewGuid().ToString("N")),
                    ScopeName.Create("irrelevant"), null, null));

            Assert.Equal(AdminMutationStatus.NotFound, result.Status);
        });
    }

    // ---------- Negative / idempotent branch coverage ----------

    [Fact]
    public async Task AttachScopeAsync_ResourceDoesNotExist_ReturnsNotFound()
    {
        string tag = Guid.NewGuid().ToString("N");
        string scopeName = $"{tag}-scope";
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext configDb = sp.GetRequiredService<ConfigurationDbContext>();
            configDb.ApiScopes.Add(new ApiScope { Name = scopeName, Enabled = true });
            await configDb.SaveChangesAsync();
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            AdminMutationResult result =
                await service.AttachScopeAsync(ScopeName.Create($"{tag}-missing-api"), ScopeName.Create(scopeName));

            Assert.Equal(AdminMutationStatus.NotFound, result.Status);
        });
    }

    [Fact]
    public async Task AttachScopeAsync_ScopeAlreadyAttached_IsIdempotentAndReturnsSuccess()
    {
        string tag = Guid.NewGuid().ToString("N");
        string name = $"{tag}-api";
        string scopeName = $"{tag}-scope";
        await SeedApiResourceAsync(new ApiResource { Name = name, Enabled = true });
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext configDb = sp.GetRequiredService<ConfigurationDbContext>();
            configDb.ApiScopes.Add(new ApiScope { Name = scopeName, Enabled = true });
            await configDb.SaveChangesAsync();
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();
            AdminMutationResult firstResult =
                await service.AttachScopeAsync(ScopeName.Create(name), ScopeName.Create(scopeName));
            Assert.True(firstResult.Succeeded);
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            AdminMutationResult result =
                await service.AttachScopeAsync(ScopeName.Create(name), ScopeName.Create(scopeName));

            Assert.True(result.Succeeded);
            ApiResourceEditorModel? editor = await service.GetForEditAsync(ScopeName.Create(name));
            Assert.Single(editor!.Scopes);
        });
    }

    [Fact]
    public async Task CreateScopeAsync_ResourceDoesNotExist_ReturnsNotFound()
    {
        string tag = Guid.NewGuid().ToString("N");

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            AdminMutationResult result = await service.CreateScopeAsync(
                new CreateApiResourceScopeCommand(ScopeName.Create($"{tag}-missing-api"), $"{tag}-scope", null));

            Assert.Equal(AdminMutationStatus.NotFound, result.Status);
        });
    }

    [Fact]
    public async Task DetachScopeAsync_ScopeNotAttached_ReturnsNotFound()
    {
        string tag = Guid.NewGuid().ToString("N");
        string name = $"{tag}-api";
        await SeedApiResourceAsync(new ApiResource { Name = name, Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            AdminMutationResult result =
                await service.DetachScopeAsync(ScopeName.Create(name), ScopeName.Create($"{tag}-never-attached"));

            Assert.Equal(AdminMutationStatus.NotFound, result.Status);
        });
    }

    [Fact]
    public async Task AddClaimAsync_ResourceDoesNotExist_ReturnsNotFound()
    {
        string tag = Guid.NewGuid().ToString("N");

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            AdminMutationResult result = await service.AddClaimAsync(
                new AddApiResourceClaimCommand(ScopeName.Create($"{tag}-missing-api"), ClaimType.Create("department")));

            Assert.Equal(AdminMutationStatus.NotFound, result.Status);
        });
    }

    [Fact]
    public async Task AddClaimAsync_ClaimAlreadyPresent_IsIdempotent()
    {
        string tag = Guid.NewGuid().ToString("N");
        string name = $"{tag}-api";
        await SeedApiResourceAsync(new ApiResource { Name = name, Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            AdminMutationResult res1 =
                await service.AddClaimAsync(new AddApiResourceClaimCommand(ScopeName.Create(name),
                    ClaimType.Create("department")));
            AdminMutationResult res2 =
                await service.AddClaimAsync(new AddApiResourceClaimCommand(ScopeName.Create(name),
                    ClaimType.Create("department")));
            Assert.True(res1.Succeeded);
            Assert.True(res2.Succeeded);

            ApiResourceEditorModel? editor = await service.GetForEditAsync(ScopeName.Create(name));
            Assert.Single(editor!.Claims);
        });
    }

    [Fact]
    public async Task RemoveClaimAsync_ClaimDoesNotExist_ReturnsNotFound()
    {
        string tag = Guid.NewGuid().ToString("N");
        string name = $"{tag}-api";
        await SeedApiResourceAsync(new ApiResource { Name = name, Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            AdminMutationResult result =
                await service.RemoveClaimAsync(ScopeName.Create(name), ClaimType.Create("never-added"));

            Assert.Equal(AdminMutationStatus.NotFound, result.Status);
        });
    }

    [Fact]
    public async Task SetEnabledAsync_ResourceDoesNotExist_ReturnsNotFound()
    {
        string tag = Guid.NewGuid().ToString("N");

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            AdminMutationResult result = await service.SetEnabledAsync(ScopeName.Create($"{tag}-missing-api"), false);

            Assert.Equal(AdminMutationStatus.NotFound, result.Status);
        });
    }

    [Fact]
    public async Task RevokeSecretAsync_ResourceDoesNotExist_ReturnsNotFound()
    {
        string tag = Guid.NewGuid().ToString("N");

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            AdminMutationResult result = await service.RevokeSecretAsync(ScopeName.Create($"{tag}-missing-api"), 1);

            Assert.Equal(AdminMutationStatus.NotFound, result.Status);
        });
    }

    [Fact]
    public async Task AddSecretAsync_ExpirationProvided_PersistsExpiration()
    {
        string tag = Guid.NewGuid().ToString("N");
        string name = $"{tag}-api";
        DateTime expiration = DateTime.UtcNow.AddDays(30);
        await SeedApiResourceAsync(new ApiResource { Name = name, Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            ApiResourceAddSecretResult result =
                await service.AddSecretAsync(
                    new AddApiResourceSecretCommand(ScopeName.Create(name), "desc", expiration));
            Assert.True(result.Success);

            ApiResourceEditorModel? editor = await service.GetForEditAsync(ScopeName.Create(name));
            ApiResourceSecretItem secret = Assert.Single(editor!.Secrets);
            Assert.NotNull(secret.Expiration);
        });
    }

    [Fact]
    public async Task CreateScopeAsync_CreatesAndAttachesScope_ThenDetachPreservesTheSystemScope()
    {
        string tag = Guid.NewGuid().ToString("N");
        string resourceName = $"{tag}-api";
        string scopeName = $"{tag}-scope";
        await SeedApiResourceAsync(new ApiResource { Name = resourceName, Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();
            AdminMutationResult created = await service.CreateScopeAsync(
                new CreateApiResourceScopeCommand(ScopeName.Create(resourceName), scopeName, "Scope display"));

            Assert.True(created.Succeeded);
            Assert.Contains(scopeName, (await service.GetForEditAsync(ScopeName.Create(resourceName)))!.Scopes);
            Assert.Contains(scopeName, await service.GetAllApiScopeNamesAsync());

            AdminMutationResult detached =
                await service.DetachScopeAsync(ScopeName.Create(resourceName), ScopeName.Create(scopeName));

            Assert.True(detached.Succeeded);
            Assert.DoesNotContain(scopeName, (await service.GetForEditAsync(ScopeName.Create(resourceName)))!.Scopes);
            Assert.Contains(scopeName, await service.GetAllApiScopeNamesAsync());
        });
    }

    [Fact]
    public async Task SetEnabledAsync_ThenDeleteAsync_PersistsBothSuccessfulMutations()
    {
        string name = $"{Guid.NewGuid():N}-api";
        await SeedApiResourceAsync(new ApiResource { Name = name, Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();

            Assert.True((await service.SetEnabledAsync(ScopeName.Create(name), false)).Succeeded);
            Assert.False((await service.GetForEditAsync(ScopeName.Create(name)))!.Enabled);

            Assert.True((await service.DeleteAsync(ScopeName.Create(name))).Succeeded);
            Assert.Null(await service.GetForEditAsync(ScopeName.Create(name)));
        });
    }

    [Fact]
    public async Task RevokeSecretAsync_ExistingSecret_RemovesTheSecretWithoutReturningItsValue()
    {
        string name = $"{Guid.NewGuid():N}-api";
        await SeedApiResourceAsync(new ApiResource { Name = name, Enabled = true });

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();
            ApiResourceAddSecretResult added =
                await service.AddSecretAsync(new AddApiResourceSecretCommand(ScopeName.Create(name), "temporary",
                    null));
            ApiResourceSecretItem secret =
                Assert.Single((await service.GetForEditAsync(ScopeName.Create(name)))!.Secrets);

            Assert.True(added.Success);
            Assert.False(string.IsNullOrWhiteSpace(added.PlaintextSecret));
            Assert.True((await service.RevokeSecretAsync(ScopeName.Create(name), secret.Id)).Succeeded);
            Assert.Empty((await service.GetForEditAsync(ScopeName.Create(name)))!.Secrets);
        });
    }

    [Fact]
    public async Task Should_IssueFourReadCommands_When_LoadingResourceWithCollections()
    {
        string name = $"{Guid.NewGuid():N}-split-api";
        ApiResource resource = new()
        {
            Name = name,
            DisplayName = "Split Display",
            Enabled = true,
            Secrets = new List<ApiResourceSecret> { new() { Value = "s1" } },
            Scopes = new List<ApiResourceScope> { new() { Scope = "scope1" } },
            UserClaims = new List<ApiResourceClaim> { new() { Type = "claim1" } }
        };

        await SeedApiResourceAsync(resource);

        _factory.ConfigurationCommands.Reset();

        await _factory.RunInScopeAsync(async sp =>
        {
            IApiResourceEditorService service = sp.GetRequiredService<IApiResourceEditorService>();
            ApiResourceEditorModel? model = await service.GetForEditAsync(ScopeName.Create(name));

            Assert.NotNull(model);
            Assert.Single(model!.Secrets);
            Assert.Single(model.Scopes);
            Assert.Single(model.Claims);
        });

        Assert.Equal(4, _factory.ConfigurationCommands.ReadCount);
    }
}
