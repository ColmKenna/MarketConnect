using System.Data;
using System.Security.Claims;
using MarketConnect.Admin.Services;
using MarketConnect.Admin.Services.AuditLogs;
using MarketConnect.Admin.Services.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Admin.Data.Adapters;

/// <summary>
///     EF/ASP.NET Core Identity-backed <see cref="IIdentityUserAdministrationStore" /> adapter. Owns
///     every direct dependency on <see cref="ApplicationUser" />/<see cref="ApplicationDbContext" />,
///     including the transactional protected-admin invariants (self-demotion and last-administrator
///     protection) that must be evaluated atomically alongside the role-membership check they guard.
/// </summary>
public sealed class EfIdentityUserAdministrationStore(
    ApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    TimeProvider timeProvider) : IIdentityUserAdministrationStore
{
    private readonly ApplicationDbContext _dbContext = dbContext;
    private readonly RoleManager<IdentityRole> _roleManager = roleManager;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly UserManager<ApplicationUser> _userManager = userManager;

    public async Task<ListResult<UserListItem>> GetUsersAsync(
        ListQuery query,
        CancellationToken cancellationToken = default)
    {
        Pagination pagination = query.Pagination.Normalize();

        IQueryable<ApplicationUser> dbQuery = ApplyFilter(_dbContext.Users.AsNoTracking(), query.Filter);

        int totalCount = await dbQuery.CountAsync(cancellationToken);

        DateTimeOffset now = _timeProvider.GetUtcNow();

        List<UserListItem> items = await dbQuery
            .OrderBy(u => u.UserName)
            .Skip(pagination.Skip)
            .Take(pagination.PageSize)
            .Select(u => new UserListItem
            {
                Id = UserId.Create(u.Id),
                UserName = u.UserName ?? u.Id,
                Email = u.Email,
                FullName = u.FullName,
                IsLockedOut = u.LockoutEnd.HasValue && u.LockoutEnd.Value > now,
                LockoutEnd = u.LockoutEnd
            })
            .ToListAsync(cancellationToken);

        return new ListResult<UserListItem>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = pagination.PageNumber,
            PageSize = pagination.PageSize
        };
    }

    public async Task<UserUnlockOutcome> UnlockUserAsync(
        UserActionContext context, CancellationToken cancellationToken = default)
    {
        string userIdStr = context.Target.Value ?? string.Empty;
        string? actingUserIdStr = context.ActingUser?.Value;
        ApplicationUser? user = await _userManager.FindByIdAsync(userIdStr);
        if (user is null) return new UserUnlockOutcome(UserUnlockResult.NotFound, userIdStr);

        string targetName = user.UserName ?? user.Id;

        if (IsSelfAction(actingUserIdStr, user.Id))
            return new UserUnlockOutcome(UserUnlockResult.SelfActionBlocked, targetName);

        IdentityResult lockoutResult = await _userManager.SetLockoutEndDateAsync(user, null);
        if (!lockoutResult.Succeeded) return new UserUnlockOutcome(UserUnlockResult.Failed(lockoutResult), targetName);

        IdentityResult resetResult = await _userManager.ResetAccessFailedCountAsync(user);
        if (!resetResult.Succeeded) return new UserUnlockOutcome(UserUnlockResult.Failed(resetResult), targetName);

        return new UserUnlockOutcome(UserUnlockResult.Succeeded, targetName);
    }

    public async Task<UserCreateOutcome> CreateUserAsync(
        UserCreateInputModel input, CancellationToken cancellationToken = default)
    {
        string userName = input.UserName?.Trim() ?? string.Empty;
        var user = new ApplicationUser
        {
            UserName = userName,
            Email = input.Email.Trim(),
            FullName = string.IsNullOrWhiteSpace(input.FullName) ? null : input.FullName.Trim(),
            EmailConfirmed = true
        };

        IdentityResult result = await _userManager.CreateAsync(user, input.Password);
        if (!result.Succeeded)
        {
            AuditReasonCode reasonCode =
                result.Errors.Any(e => e.Code.StartsWith("Duplicate", StringComparison.Ordinal))
                    ? AuditReasonCode.NameCollision
                    : AuditReasonCode.ValidationFailed;
            return new UserCreateOutcome(UserCreateResult.Failed(result.Errors.Select(e => e.Description).ToList()),
                reasonCode);
        }

        return new UserCreateOutcome(UserCreateResult.Succeeded(user.Id), AuditReasonCode.Succeeded);
    }

    public async Task<UserAccountDetails?> FindUserDetailsAsync(UserId userId,
        CancellationToken cancellationToken = default)
    {
        string userIdStr = userId.Value ?? string.Empty;
        ApplicationUser? user = await _userManager.FindByIdAsync(userIdStr);
        if (user is null) return null;

        var assignedRoles = (await _userManager.GetRolesAsync(user)).OrderBy(r => r).ToList();
        List<string> allRoles =
            await _roleManager.Roles.Select(r => r.Name!).OrderBy(r => r).ToListAsync(cancellationToken);
        var claims = (await _userManager.GetClaimsAsync(user))
            .Select(c => new UserClaim(c.Type, c.Value))
            .ToList();

        return new UserAccountDetails(
            UserId.Create(user.Id),
            user.UserName ?? user.Id,
            user.Email,
            user.FullName,
            user.LockoutEnd.HasValue && user.LockoutEnd.Value > _timeProvider.GetUtcNow(),
            user.LockoutEnd,
            assignedRoles,
            allRoles,
            claims);
    }

    public Task<RoleAdditionOutcome> AddRoleAsync(UserId userId, string role,
        CancellationToken cancellationToken = default)
    {
        string userIdStr = userId.Value ?? string.Empty;

        return AdminStoreTransactionRunner.ExecuteAsync(
            _dbContext,
            async token =>
            {
                ApplicationUser? user = await _userManager.FindByIdAsync(userIdStr);
                if (user is null) return new RoleAdditionOutcome(RoleAdditionStatus.UserNotFound, userIdStr, null);

                string targetName = user.UserName ?? user.Id;

                if (!await _roleManager.RoleExistsAsync(role))
                    return new RoleAdditionOutcome(RoleAdditionStatus.RoleNotFound, targetName, null);

                if (await _userManager.IsInRoleAsync(user, role))
                    return new RoleAdditionOutcome(RoleAdditionStatus.AlreadyMember, targetName, null);

                return await AdminStoreTransactionRunner.WithTransactionAsync(
                    _dbContext,
                    async (transaction, txToken) =>
                    {
                        IdentityResult result = await _userManager.AddToRoleAsync(user, role);
                        if (!result.Succeeded)
                        {
                            await transaction.RollbackAsync(txToken);
                            return new RoleAdditionOutcome(RoleAdditionStatus.ValidationFailed, targetName,
                                IdentityResultFormatting.FormatErrors(result));
                        }

                        await _dbContext.SaveChangesAsync(txToken);
                        await transaction.CommitAsync(txToken);

                        return new RoleAdditionOutcome(RoleAdditionStatus.Added, targetName, null);
                    },
                    cancellationToken: token);
            },
            cancellationToken);
    }

    public Task<RoleRemovalOutcome> RemoveRoleAsync(
        UserId userId,
        string role,
        string protectedRoleName,
        UserId? actingUserId,
        CancellationToken cancellationToken = default)
    {
        string userIdStr = userId.Value ?? string.Empty;
        string? actingUserIdStr = actingUserId?.Value;

        return AdminStoreTransactionRunner.ExecuteInTransactionAsync(
            _dbContext,
            async (transaction, token) =>
            {
                ApplicationUser? user = await _userManager.FindByIdAsync(userIdStr);
                if (user is null)
                {
                    await transaction.RollbackAsync(token);
                    return new RoleRemovalOutcome(RoleRemovalStatus.UserNotFound, userIdStr, false, null);
                }

                string targetName = user.UserName ?? user.Id;
                IdentityRole? roleEntity = await _roleManager.FindByNameAsync(role);
                if (roleEntity is null)
                {
                    await transaction.RollbackAsync(token);
                    return new RoleRemovalOutcome(RoleRemovalStatus.RoleNotFound, targetName, false, null);
                }

                bool isMember = await _dbContext.UserRoles.AnyAsync(
                    ur => ur.UserId == user.Id && ur.RoleId == roleEntity.Id, token);
                if (!isMember)
                {
                    await transaction.CommitAsync(token);
                    return new RoleRemovalOutcome(RoleRemovalStatus.Succeeded, targetName, false, null);
                }

                if (string.Equals(roleEntity.Name, protectedRoleName, StringComparison.OrdinalIgnoreCase))
                {
                    if (IsSelfAction(actingUserIdStr, user.Id))
                    {
                        await transaction.RollbackAsync(token);
                        return new RoleRemovalOutcome(RoleRemovalStatus.SelfDemotionBlocked, targetName, false, null);
                    }

                    int protectedMemberCount = await _dbContext.UserRoles
                        .CountAsync(ur => ur.RoleId == roleEntity.Id, token);
                    if (protectedMemberCount <= 1)
                    {
                        await transaction.RollbackAsync(token);
                        return new RoleRemovalOutcome(RoleRemovalStatus.LastProtectedMemberBlocked, targetName, false,
                            null);
                    }
                }

                IdentityResult result = await _userManager.RemoveFromRoleAsync(user, roleEntity.Name!);
                if (!result.Succeeded)
                {
                    await transaction.RollbackAsync(token);
                    return new RoleRemovalOutcome(RoleRemovalStatus.ValidationFailed, targetName, false,
                        IdentityResultFormatting.FormatErrors(result));
                }

                await _dbContext.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
                return new RoleRemovalOutcome(RoleRemovalStatus.Succeeded, targetName, true, null);
            },
            IsolationLevel.Serializable,
            cancellationToken);
    }

    public Task<ClaimMutationOutcome> AddClaimAsync(
        UserId userId, UserClaim claim, CancellationToken cancellationToken = default)
    {
        string claimType = claim.Type ?? string.Empty;
        string claimValue = claim.Value ?? string.Empty;
        string userIdStr = userId.Value ?? string.Empty;

        return AdminStoreTransactionRunner.ExecuteAsync(
            _dbContext,
            async token =>
            {
                ApplicationUser? user = await _userManager.FindByIdAsync(userIdStr);
                if (user is null) return new ClaimMutationOutcome(ClaimMutationStatus.UserNotFound, userIdStr, null);

                string targetName = user.UserName ?? user.Id;

                return await AdminStoreTransactionRunner.WithTransactionAsync(
                    _dbContext,
                    async (transaction, txToken) =>
                    {
                        bool alreadyExists = await _dbContext.UserClaims.AnyAsync(
                            userClaim => userClaim.UserId == userIdStr
                                         && userClaim.ClaimType == claimType
                                         && userClaim.ClaimValue == claimValue,
                            txToken);
                        if (alreadyExists)
                        {
                            await transaction.RollbackAsync(txToken);
                            return new ClaimMutationOutcome(ClaimMutationStatus.AlreadyExists, targetName, null);
                        }

                        IdentityResult result = await _userManager.AddClaimAsync(user, new Claim(claimType, claimValue));
                        if (!result.Succeeded)
                        {
                            await transaction.RollbackAsync(txToken);
                            return new ClaimMutationOutcome(ClaimMutationStatus.ValidationFailed, targetName,
                                IdentityResultFormatting.FormatErrors(result));
                        }

                        await _dbContext.SaveChangesAsync(txToken);
                        await transaction.CommitAsync(txToken);

                        return new ClaimMutationOutcome(ClaimMutationStatus.Applied, targetName, null);
                    },
                    IsolationLevel.Serializable,
                    token);
            },
            cancellationToken);
    }

    public Task<ClaimMutationOutcome> RemoveClaimAsync(
        UserId userId, UserClaim claim, CancellationToken cancellationToken = default)
    {
        string claimType = claim.Type ?? string.Empty;
        string claimValue = claim.Value ?? string.Empty;
        string userIdStr = userId.Value ?? string.Empty;

        return AdminStoreTransactionRunner.ExecuteAsync(
            _dbContext,
            async token =>
            {
                ApplicationUser? user = await _userManager.FindByIdAsync(userIdStr);
                if (user is null) return new ClaimMutationOutcome(ClaimMutationStatus.UserNotFound, userIdStr, null);

                string targetName = user.UserName ?? user.Id;

                return await AdminStoreTransactionRunner.WithTransactionAsync(
                    _dbContext,
                    async (transaction, txToken) =>
                    {
                        IdentityResult result =
                            await _userManager.RemoveClaimAsync(user, new Claim(claimType, claimValue));
                        if (!result.Succeeded)
                        {
                            await transaction.RollbackAsync(txToken);
                            return new ClaimMutationOutcome(ClaimMutationStatus.ValidationFailed, targetName,
                                IdentityResultFormatting.FormatErrors(result));
                        }

                        await _dbContext.SaveChangesAsync(txToken);
                        await transaction.CommitAsync(txToken);

                        return new ClaimMutationOutcome(ClaimMutationStatus.Applied, targetName, null);
                    },
                    cancellationToken: token);
            },
            cancellationToken);
    }

    public Task<SecurityStampRotationOutcome> RotateSecurityStampAsync(
        UserActionContext context, CancellationToken cancellationToken = default)
    {
        UserId userId = context.Target;
        string userIdStr = userId.Value ?? string.Empty;
        string? actingUserIdStr = context.ActingUser?.Value;

        return AdminStoreTransactionRunner.ExecuteInTransactionAsync(
            _dbContext,
            async (transaction, token) =>
            {
                ApplicationUser? user = await _userManager.FindByIdAsync(userIdStr);
                if (user is null)
                {
                    await transaction.RollbackAsync(token);
                    return new SecurityStampRotationOutcome(SecurityStampRotationStatus.UserNotFound, userIdStr);
                }

                string targetName = user.UserName ?? user.Id;
                if (IsSelfAction(actingUserIdStr, user.Id))
                {
                    await transaction.RollbackAsync(token);
                    return new SecurityStampRotationOutcome(SecurityStampRotationStatus.SelfActionBlocked, targetName);
                }

                IdentityResult stampResult = await _userManager.UpdateSecurityStampAsync(user);
                if (!stampResult.Succeeded)
                    throw new InvalidOperationException("The user's security stamp could not be updated.");

                if (RotateSessionVersionIfMember(user))
                    await _dbContext.SaveChangesAsync(token);

                await transaction.CommitAsync(token);
                return new SecurityStampRotationOutcome(SecurityStampRotationStatus.Succeeded, targetName);
            },
            cancellationToken: cancellationToken);
    }

    public Task<PasswordResetOutcome> ResetPasswordAsync(
        UserId userId, string newPassword, CancellationToken cancellationToken = default)
    {
        string userIdStr = userId.Value ?? string.Empty;

        return AdminStoreTransactionRunner.ExecuteAsync(
            _dbContext,
            async token =>
            {
                ApplicationUser? user = await _userManager.FindByIdAsync(userIdStr);
                if (user is null) return new PasswordResetOutcome(PasswordResetStatus.UserNotFound, userIdStr, null);

                string targetName = user.UserName ?? user.Id;

                return await AdminStoreTransactionRunner.WithTransactionAsync(
                    _dbContext,
                    async (transaction, txToken) =>
                    {
                        string resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
                        IdentityResult result = await _userManager.ResetPasswordAsync(user, resetToken, newPassword);

                        if (!result.Succeeded)
                        {
                            await transaction.RollbackAsync(txToken);
                            return new PasswordResetOutcome(PasswordResetStatus.ValidationFailed, targetName,
                                IdentityResultFormatting.FormatErrors(result));
                        }

                        RotateSessionVersionIfMember(user);

                        await _dbContext.SaveChangesAsync(txToken);
                        await transaction.CommitAsync(txToken);

                        return new PasswordResetOutcome(PasswordResetStatus.Succeeded, targetName, null);
                    },
                    cancellationToken: token);
            },
            cancellationToken);
    }

    public Task<UserSuspendOutcome> SuspendUserAsync(
        UserActionContext context, CancellationToken cancellationToken = default)
    {
        UserId userId = context.Target;
        string userIdStr = userId.Value ?? string.Empty;
        string? actingUserIdStr = context.ActingUser?.Value;

        return AdminStoreTransactionRunner.ExecuteAsync(
            _dbContext,
            async token =>
            {
                ApplicationUser? user = await _userManager.FindByIdAsync(userIdStr);
                if (user is null) return new UserSuspendOutcome(UserSuspendStatus.UserNotFound, userIdStr);

                string targetName = user.UserName ?? user.Id;

                if (IsSelfAction(actingUserIdStr, user.Id))
                    return new UserSuspendOutcome(UserSuspendStatus.SelfActionBlocked, targetName);

                return await AdminStoreTransactionRunner.WithTransactionAsync(
                    _dbContext,
                    async (transaction, txToken) =>
                    {
                        IdentityResult result =
                            await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
                        if (!result.Succeeded)
                        {
                            await transaction.RollbackAsync(txToken);
                            return new UserSuspendOutcome(UserSuspendStatus.ValidationFailed, targetName);
                        }

                        if (user.SessionVersion.HasValue)
                        {
                            Guid nextVersion = Guid.NewGuid();
                            while (nextVersion == user.SessionVersion.Value)
                                nextVersion = Guid.NewGuid();

                            user.SessionVersion = nextVersion;
                        }

                        IdentityResult stampResult = await _userManager.UpdateSecurityStampAsync(user);
                        if (!stampResult.Succeeded)
                        {
                            await transaction.RollbackAsync(txToken);
                            return new UserSuspendOutcome(UserSuspendStatus.ValidationFailed, targetName);
                        }

                        await _dbContext.SaveChangesAsync(txToken);
                        await transaction.CommitAsync(txToken);

                        return new UserSuspendOutcome(UserSuspendStatus.Succeeded, targetName);
                    },
                    cancellationToken: token);
            },
            cancellationToken);
    }

    public Task<UserDeleteOutcome> DeleteUserAsync(
        UserActionContext context, CancellationToken cancellationToken = default)
    {
        UserId userId = context.Target;
        string userIdStr = userId.Value ?? string.Empty;
        string? actingUserIdStr = context.ActingUser?.Value;

        return AdminStoreTransactionRunner.ExecuteAsync(
            _dbContext,
            async token =>
            {
                ApplicationUser? user = await _userManager.FindByIdAsync(userIdStr);
                if (user is null) return new UserDeleteOutcome(UserDeleteStatus.UserNotFound, userIdStr);

                string targetName = user.UserName ?? user.Id;

                if (IsSelfAction(actingUserIdStr, user.Id))
                    return new UserDeleteOutcome(UserDeleteStatus.SelfActionBlocked, targetName);

                return await AdminStoreTransactionRunner.WithTransactionAsync(
                    _dbContext,
                    async (transaction, txToken) =>
                    {
                        IdentityResult result = await _userManager.DeleteAsync(user);
                        if (!result.Succeeded)
                        {
                            await transaction.RollbackAsync(txToken);
                            return new UserDeleteOutcome(UserDeleteStatus.ValidationFailed, targetName);
                        }

                        // Note: Since DeleteAsync doesn't always automatically persist everything depending on how UserManager is configured, 
                        // ensure DB is saved.
                        await _dbContext.SaveChangesAsync(txToken);
                        await transaction.CommitAsync(txToken);

                        return new UserDeleteOutcome(UserDeleteStatus.Succeeded, targetName);
                    },
                    cancellationToken: token);
            },
            cancellationToken);
    }

    private static bool IsSelfAction(string? actingUserId, string targetUserId) =>
        !string.IsNullOrWhiteSpace(actingUserId) &&
        string.Equals(actingUserId, targetUserId, StringComparison.Ordinal);

    private static bool RotateSessionVersionIfMember(ApplicationUser user)
    {
        if (user.RegistrationConsentUtc is null && user.SessionVersion is null)
            return false;

        Guid updated = Guid.NewGuid();
        while (updated == user.SessionVersion)
            updated = Guid.NewGuid();

        user.SessionVersion = updated;
        user.ConcurrencyStamp = Guid.NewGuid().ToString();
        return true;
    }

    private static IQueryable<ApplicationUser> ApplyFilter(IQueryable<ApplicationUser> query, string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter)) return query;

        string? escaped = LikeExtensions.EscapeLikePattern(filter.Trim().ToUpperInvariant());
        string pattern = $"%{escaped}%";

        return query.Where(u =>
            (u.NormalizedUserName != null && EF.Functions.Like(u.NormalizedUserName, pattern)) ||
            (u.NormalizedEmail != null && EF.Functions.Like(u.NormalizedEmail, pattern)) ||
            (u.FullName != null && EF.Functions.Like(u.FullName.ToUpper(), pattern)));
    }
}