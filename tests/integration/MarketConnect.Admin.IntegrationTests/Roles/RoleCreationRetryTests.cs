using MarketConnect.Admin.Data;
using MarketConnect.Admin.Services.Roles;
using MarketConnect.Admin.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MarketConnect.Admin.Tests.Roles;

[Collection(Task02SqlServerCollection.Name)]
public sealed class RoleCreationRetryTests(Task02SqlServerFactory factory)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Should_ResetOutcomeAndRetryOrRollBack_When_RoleCreationFailsBeforeCommit(bool transient)
    {
        string roleName = $"retry-role-{Guid.NewGuid():N}";
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;

        var db = services.GetRequiredService<ApplicationDbContext>();
        var store = services.GetRequiredService<IRoleAdministrationStore>();
        int inserts = 0;
        db.SavingChanges += (_, _) =>
        {
            if (db.ChangeTracker.Entries<IdentityRole>().Any(e => e.State == EntityState.Added))
                inserts++;
        };
        db.SavedChanges += (_, _) =>
        {
            if (inserts != 1)
                return;
            if (transient)
                throw new TimeoutException("Simulated transient failure.");
            throw new InvalidOperationException("Simulated permanent failure.");
        };

        if (transient)
        {
            (RoleCreateOutcome status, RoleId? roleId, string? errorMessage) =
                await store.CreateRoleAsync(new RoleCreateInputModel { Name = roleName });
            Assert.Equal(RoleCreateOutcome.Succeeded, status);
            Assert.NotNull(roleId);
            Assert.Null(errorMessage);
            Assert.Equal(2, inserts);
        }
        else
        {
            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                store.CreateRoleAsync(new RoleCreateInputModel { Name = roleName }));
            Assert.Equal("Simulated permanent failure.", error.Message);
            Assert.Equal(1, inserts);
        }

        await using AsyncServiceScope check = factory.Services.CreateAsyncScope();
        var roleManager = check.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        Assert.Equal(transient, await roleManager.RoleExistsAsync(roleName));
    }
}
