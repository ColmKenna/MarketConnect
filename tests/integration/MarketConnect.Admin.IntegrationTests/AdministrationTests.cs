using MarketConnect.Admin.Data;
using MarketConnect.Admin.Services.SecretReveals;
using MarketConnect.Admin.Services.Secrets;
using MarketConnect.Admin.Services.Users;
using MarketConnect.Admin.Services.Roles;
using MarketConnect.Admin.Tests.Infrastructure;
using MarketConnect.App;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MarketConnect.Admin.Tests;

public sealed class AdministrationTests(AdminWebFactory factory) : IClassFixture<AdminWebFactory>
{
    [Fact]
    public async Task InsertingTheSameDigestTwiceReportsCollision()
    {
        var security = SecretSecurityContext.Create(new UserId("actor"), SecretRevealPurpose.ClientCreated, "client");
        var now = TimeProvider.System.GetUtcNow();
        byte[] digest = new byte[32];
        async Task<SecretRevealInsertStatus> InsertAsync(string payload)
        {
            using var scope = factory.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<ISecretRevealStore>();
            return await store.TryInsertAsync(digest, security, payload, now, now.AddMinutes(1));
        }

        Assert.Equal(SecretRevealInsertStatus.Inserted, await InsertAsync("original"));
        Assert.Equal(SecretRevealInsertStatus.DigestCollision, await InsertAsync("replacement"));
    }

    [Fact]
    public async Task BootstrapCreatesConfirmedAdminAndDoesNotResetExistingCredentials()
    {
        const string email = "bootstrap@example.test";
        var config = new ConfigurationManager();
        await AdminBootstrapper.BootstrapSysAdminAsync(factory.Services, config);
        config["AdminBootstrap:Email"] = email;
        config["AdminBootstrap:Password"] = "Example!123456";
        await AdminBootstrapper.BootstrapSysAdminAsync(factory.Services, config);
        config["AdminBootstrap:Password"] = "Replacement!123456";
        await AdminBootstrapper.BootstrapSysAdminAsync(factory.Services, config);

        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = await users.FindByEmailAsync(email);
        Assert.NotNull(admin);
        Assert.True(admin.EmailConfirmed);
        Assert.True(await users.IsInRoleAsync(admin, Config.SysAdminRole));
        Assert.True(await users.CheckPasswordAsync(admin, "Example!123456"));
    }

    [Fact]
    public async Task RolesEnforceUniqueNamesAndProtectionBeforeDeletion()
    {
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IRoleAdministrationStore>();
        var input = new RoleCreateInputModel { Name = "Reviewers" };
        var created = await store.CreateRoleAsync(input);
        Assert.Equal(RoleCreateOutcome.Succeeded, created.Status);
        var id = created.RoleId!.Value;
        Assert.Equal(input.Name, (await store.FindRoleAsync(id))?.Name);
        Assert.Equal(RoleCreateOutcome.NameCollision, (await store.CreateRoleAsync(input)).Status);
        Assert.Equal(RoleDeleteOutcome.ProtectedRoleBlocked, (await store.DeleteRoleAsync(id, "reviewers")).Status);
        Assert.Equal(RoleDeleteOutcome.Succeeded, (await store.DeleteRoleAsync(id, Config.SysAdminRole)).Status);
        Assert.Null(await store.FindRoleAsync(id));
        Assert.Equal(RoleDeleteOutcome.RoleNotFound, (await store.DeleteRoleAsync(id, Config.SysAdminRole)).Status);
    }

    [Fact]
    public void ReviewerLocalityLookupRejectsAmbiguousNamesAndLimitsSuggestions()
    {
        Assert.Null(Localities.Find("Newtown"));
        Assert.Null(Localities.Find(null));
        Assert.Equal("Maynooth, Kildare", Localities.Find(" maynooth ")?.Name);
        Assert.Empty(Localities.Suggest("D"));
        Assert.Empty(Localities.Suggest("Du", 0));
        Assert.Empty(Localities.Suggest("zzzz"));
        Assert.StartsWith("Du", Assert.Single(Localities.Suggest("du", 1)), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Maynooth, Kildare", Localities.Suggest("Maynooth, Kildare"));
    }
}
