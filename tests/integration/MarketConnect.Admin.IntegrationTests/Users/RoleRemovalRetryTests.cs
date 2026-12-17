using MarketConnect.Admin.Data;
using MarketConnect.Admin.Services.Users;
using MarketConnect.Admin.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MarketConnect.Admin.Tests.Users;

[Collection(Task02SqlServerCollection.Name)]
public sealed class RoleRemovalRetryTests(Task02SqlServerFactory factory)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Should_ReloadMembershipOrRollBack_When_RoleRemovalFailsBeforeCommit(bool transient)
    {
        string tag = Guid.NewGuid().ToString("N");
        string role = $"staff-{tag}";
        var member = new ApplicationUser { UserName = $"member-{tag}", Email = $"{tag}@example.test" };
        await using var scope = factory.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        Assert.True((await users.CreateAsync(member)).Succeeded);
        Assert.True((await roles.CreateAsync(new IdentityRole(role))).Succeeded);
        Assert.True((await users.AddToRoleAsync(member, role)).Succeeded);

        var db = services.GetRequiredService<ApplicationDbContext>();
        var store = services.GetRequiredService<IIdentityUserAdministrationStore>();
        int deletions = 0;
        db.SavingChanges += (_, _) =>
        {
            if (db.ChangeTracker.Entries<IdentityUserRole<string>>().Any(e => e.State == EntityState.Deleted))
                deletions++;
        };
        // The first delete reached SQL Server, but its outer transaction has not committed.
        db.SavedChanges += (_, _) =>
        {
            if (deletions != 1)
                return;
            if (transient)
                throw new TimeoutException("Simulated transient failure.");
            throw new InvalidOperationException("Simulated permanent failure.");
        };

        if (transient)
        {
            var result = await store.RemoveRoleAsync(UserId.Create(member.Id), role, "SysAdmin", null);
            Assert.Equal(RoleRemovalStatus.Succeeded, result.Status);
            Assert.True(result.RoleWasRemoved);
            Assert.Equal(member.UserName, result.TargetName);
            Assert.Equal(2, deletions);
        }
        else
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                store.RemoveRoleAsync(UserId.Create(member.Id), role, "SysAdmin", null));
            Assert.Equal("Simulated permanent failure.", error.Message);
            Assert.Equal(1, deletions);
        }

        await using var check = factory.Services.CreateAsyncScope();
        var reader = check.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Equal(!transient, await reader.IsInRoleAsync(member, role));
    }
}
