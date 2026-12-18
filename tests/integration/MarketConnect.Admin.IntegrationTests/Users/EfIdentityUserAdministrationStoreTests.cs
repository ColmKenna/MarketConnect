using MarketConnect.Admin.Tests.Infrastructure;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Data.Adapters;
using MarketConnect.Admin.Services.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace MarketConnect.Admin.Tests.Users;

/// <summary>
///     Focused adapter tests for <see cref="EfIdentityUserAdministrationStore" /> covering paths that
///     need a mocked <see cref="UserManager{TUser}" /> rather than end-to-end DI resolution - namely,
///     how a mid-sequence Identity failure during unlock is reported without partially applying the
///     remaining step. The rest of the port's behavior is exercised indirectly through
///     <see cref="UserListServiceTests" />, <see cref="UserCreateServiceTests" />, and
///     <see cref="UserDetailsServiceTests" /> via the real (SQLite in-memory) DI container.
/// </summary>
public class EfIdentityUserAdministrationStoreTests : IClassFixture<AdminWebFactory>
{
    private readonly AdminWebFactory _factory;

    public EfIdentityUserAdministrationStoreTests(AdminWebFactory factory)
    {
        _factory = factory;
    }

    private static ApplicationUser MakeUser(string tag, string suffix) => new()
    {
        Id = $"{tag}-user-{suffix}",
        UserName = $"{tag}-username-{suffix}",
        Email = $"{tag}-email-{suffix}@sales.local",
        FullName = $"{tag} User {suffix}",
        LockoutEnabled = true
    };

    [Fact]
    public async Task Should_DistinguishMissingUserRoleAndMembership_When_RemovingRole()
    {
        var user = MakeUser(Guid.NewGuid().ToString("N"), "role");
        var id = UserId.Create(user.Id);
        string role = $"staff-{Guid.NewGuid():N}";
        await _factory.RunInScopeAsync(async sp =>
        {
            var store = sp.GetRequiredService<IIdentityUserAdministrationStore>();
            var missing = await store.RemoveRoleAsync(id, role, role, null);
            Assert.Equal(RoleRemovalStatus.UserNotFound, missing.Status);
            Assert.Equal(user.Id, missing.TargetName);

            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(user)).Succeeded);
            var unknown = await store.RemoveRoleAsync(id, role, role, null);
            Assert.Equal(RoleRemovalStatus.RoleNotFound, unknown.Status);
            Assert.Equal(user.UserName, unknown.TargetName);

            var roles = sp.GetRequiredService<RoleManager<IdentityRole>>();
            Assert.True((await roles.CreateAsync(new IdentityRole(role))).Succeeded);
            var absent = await store.RemoveRoleAsync(id, role, role, null);
            Assert.Equal(RoleRemovalStatus.Succeeded, absent.Status);
            Assert.False(absent.RoleWasRemoved);
            Assert.Equal(user.UserName, absent.TargetName);
        });
    }

    [Theory]
    [InlineData(true, RoleRemovalStatus.SelfDemotionBlocked)]
    [InlineData(false, RoleRemovalStatus.LastProtectedMemberBlocked)]
    public async Task Should_KeepProtectedMembership_When_RemovalIsBlocked(bool self, RoleRemovalStatus expected)
    {
        var user = MakeUser(Guid.NewGuid().ToString("N"), "protected");
        var id = UserId.Create(user.Id);
        string role = $"protected-{Guid.NewGuid():N}";
        await _factory.RunInScopeAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var roles = sp.GetRequiredService<RoleManager<IdentityRole>>();
            Assert.True((await users.CreateAsync(user)).Succeeded);
            Assert.True((await roles.CreateAsync(new IdentityRole(role))).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);

            var store = sp.GetRequiredService<IIdentityUserAdministrationStore>();
            var outcome = await store.RemoveRoleAsync(id, role, role.ToUpperInvariant(), self ? id : null);
            Assert.Equal(expected, outcome.Status);
            Assert.False(outcome.RoleWasRemoved);
            Assert.Equal(user.UserName, outcome.TargetName);
        });

        await _factory.RunInScopeAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True(await users.IsInRoleAsync(user, role));
        });
    }

    [Fact]
    public async Task UnlockUserAsync_SetLockoutFailure_ReturnsIdentityErrorsWithoutResettingAccessFailures()
    {
        ApplicationUser user = MakeUser(Guid.NewGuid().ToString("N"), "lockout-failure");
        Mock<UserManager<ApplicationUser>> userManager = CreateUserManager();
        userManager.Setup(manager => manager.FindByIdAsync(user.Id)).ReturnsAsync(user);
        userManager
            .Setup(manager => manager.SetLockoutEndDateAsync(user, null))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Lockout state update failed." }));

        await _factory.RunInScopeAsync(async sp =>
        {
            var store = new EfIdentityUserAdministrationStore(
                sp.GetRequiredService<ApplicationDbContext>(),
                userManager.Object,
                sp.GetRequiredService<RoleManager<IdentityRole>>());

            UserUnlockOutcome outcome =
                await store.UnlockUserAsync(new UserActionContext(UserId.Create(user.Id), UserId.Create("admin")));

            Assert.Equal(UserUnlockStatus.Failed, outcome.Result.Status);
            Assert.Equal("Lockout state update failed.", Assert.Single(outcome.Result.Errors));
            Assert.Equal(user.UserName, outcome.TargetName);
            userManager.Verify(manager => manager.ResetAccessFailedCountAsync(It.IsAny<ApplicationUser>()),
                Times.Never);
        });
    }

    [Fact]
    public async Task UnlockUserAsync_ResetAccessFailuresFailure_ReturnsIdentityErrors()
    {
        ApplicationUser user = MakeUser(Guid.NewGuid().ToString("N"), "reset-failure");
        Mock<UserManager<ApplicationUser>> userManager = CreateUserManager();
        userManager.Setup(manager => manager.FindByIdAsync(user.Id)).ReturnsAsync(user);
        userManager
            .Setup(manager => manager.SetLockoutEndDateAsync(user, null))
            .ReturnsAsync(IdentityResult.Success);
        userManager
            .Setup(manager => manager.ResetAccessFailedCountAsync(user))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Access-failure reset failed." }));

        await _factory.RunInScopeAsync(async sp =>
        {
            var store = new EfIdentityUserAdministrationStore(
                sp.GetRequiredService<ApplicationDbContext>(),
                userManager.Object,
                sp.GetRequiredService<RoleManager<IdentityRole>>());

            UserUnlockOutcome outcome =
                await store.UnlockUserAsync(new UserActionContext(UserId.Create(user.Id), UserId.Create("admin")));

            Assert.Equal(UserUnlockStatus.Failed, outcome.Result.Status);
            Assert.Equal("Access-failure reset failed.", Assert.Single(outcome.Result.Errors));
        });
    }

    [Fact]
    public async Task UnlockUserAsync_SelfUnlock_ReturnsSelfActionBlockedWithoutMutatingLockout()
    {
        ApplicationUser user = MakeUser(Guid.NewGuid().ToString("N"), "self-unlock");
        Mock<UserManager<ApplicationUser>> userManager = CreateUserManager();
        userManager.Setup(manager => manager.FindByIdAsync(user.Id)).ReturnsAsync(user);

        await _factory.RunInScopeAsync(async sp =>
        {
            var store = new EfIdentityUserAdministrationStore(
                sp.GetRequiredService<ApplicationDbContext>(),
                userManager.Object,
                sp.GetRequiredService<RoleManager<IdentityRole>>());

            UserUnlockOutcome outcome =
                await store.UnlockUserAsync(new UserActionContext(UserId.Create(user.Id), UserId.Create(user.Id)));

            Assert.Equal(UserUnlockStatus.SelfActionBlocked, outcome.Result.Status);
            Assert.Equal(user.UserName, outcome.TargetName);
            userManager.Verify(manager => manager.SetLockoutEndDateAsync(It.IsAny<ApplicationUser>(), It.IsAny<DateTimeOffset?>()),
                Times.Never);
            userManager.Verify(manager => manager.ResetAccessFailedCountAsync(It.IsAny<ApplicationUser>()),
                Times.Never);
        });
    }

    [Fact]
    public async Task UnlockUserAsync_UserNotFound_ReturnsNotFoundWithRawIdAsTargetName()
    {
        Mock<UserManager<ApplicationUser>> userManager = CreateUserManager();
        userManager.Setup(manager => manager.FindByIdAsync("missing-user")).ReturnsAsync((ApplicationUser?)null);

        await _factory.RunInScopeAsync(async sp =>
        {
            var store = new EfIdentityUserAdministrationStore(
                sp.GetRequiredService<ApplicationDbContext>(),
                userManager.Object,
                sp.GetRequiredService<RoleManager<IdentityRole>>());

            UserUnlockOutcome outcome =
                await store.UnlockUserAsync(new UserActionContext(UserId.Create("missing-user"), UserId.Create("admin")));

            Assert.Equal(UserUnlockStatus.NotFound, outcome.Result.Status);
            Assert.Equal("missing-user", outcome.TargetName);
        });
    }

    [Fact]
    public async Task RotateSecurityStampAsync_StampUpdateFailure_ThrowsInvalidOperationException()
    {
        ApplicationUser user = MakeUser(Guid.NewGuid().ToString("N"), "stamp-failure");
        Mock<UserManager<ApplicationUser>> userManager = CreateUserManager();
        userManager.Setup(manager => manager.FindByIdAsync(user.Id)).ReturnsAsync(user);
        userManager
            .Setup(manager => manager.UpdateSecurityStampAsync(user))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Stamp rotation failed." }));

        await _factory.RunInScopeAsync(async sp =>
        {
            var store = new EfIdentityUserAdministrationStore(
                sp.GetRequiredService<ApplicationDbContext>(),
                userManager.Object,
                sp.GetRequiredService<RoleManager<IdentityRole>>());

            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                store.RotateSecurityStampAsync(new UserActionContext(UserId.Create(user.Id), UserId.Create("admin"))));

            Assert.Equal("The user's security stamp could not be updated.", error.Message);
        });
    }

    [Fact]
    public async Task RotateSecurityStampAsync_SelfRotation_ReturnsSelfActionBlockedWithoutUpdatingStamp()
    {
        ApplicationUser user = MakeUser(Guid.NewGuid().ToString("N"), "self-stamp");
        Mock<UserManager<ApplicationUser>> userManager = CreateUserManager();
        userManager.Setup(manager => manager.FindByIdAsync(user.Id)).ReturnsAsync(user);

        await _factory.RunInScopeAsync(async sp =>
        {
            var store = new EfIdentityUserAdministrationStore(
                sp.GetRequiredService<ApplicationDbContext>(),
                userManager.Object,
                sp.GetRequiredService<RoleManager<IdentityRole>>());

            SecurityStampRotationOutcome outcome = await store.RotateSecurityStampAsync(
                new UserActionContext(UserId.Create(user.Id), UserId.Create(user.Id)));

            Assert.Equal(SecurityStampRotationStatus.SelfActionBlocked, outcome.Status);
            Assert.Equal(user.UserName, outcome.TargetName);
            userManager.Verify(manager => manager.UpdateSecurityStampAsync(It.IsAny<ApplicationUser>()), Times.Never);
        });
    }

    private static Mock<UserManager<ApplicationUser>> CreateUserManager() => new(
        Mock.Of<IUserStore<ApplicationUser>>(),
        null!,
        null!,
        null!,
        null!,
        null!,
        null!,
        null!,
        null!);
}
