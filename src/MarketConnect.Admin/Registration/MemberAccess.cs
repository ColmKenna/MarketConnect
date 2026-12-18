using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using Duende.IdentityServer.EntityFramework.DbContexts;
using MarketConnect.Admin.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MarketConnect.Admin.Registration;

public enum ConfirmationResult { Invalid, Expired, AlreadyConfirmed, Confirmed }
public enum PasswordResult { Failed, NeedsConfirmation, Sent, Accepted }

/// <summary>
/// The outcome of a password check. When accepted, carries the subject and the session version
/// read under the same lock as the password proof, so a sign-in can be bound to exactly that version.
/// </summary>
public readonly record struct PasswordCheck(PasswordResult Result, string? SubjectId = null, Guid? SessionVersion = null);

public sealed class MemberAccess(ApplicationDbContext db, PersistedGrantDbContext grants,
    UserManager<ApplicationUser> users, IDataProtectionProvider protection, TimeProvider clock,
    ILogger<MemberAccess> logger)
{
    private readonly IDataProtector _links = protection.CreateProtector("Member.EmailConfirmation.v1");
    private sealed record Link(string Email, string Subject, Guid Generation, DateTimeOffset Issued);

    public void QueueConfirmation(ApplicationUser user, Guid generation)
    {
        user.ConfirmationGeneration = generation;
        var link = new Link(user.Email!, user.Id, generation, clock.GetUtcNow());
        db.RegistrationMail.Add(new RegistrationMail
        {
            Id = generation, Recipient = link.Email, Kind = RegistrationMailKind.Confirmation,
            NextAttemptUtc = link.Issued, ConfirmationToken = _links.Protect(JsonSerializer.Serialize(link))
        });
    }

    public Task<ConfirmationResult> ConfirmAsync(string? code, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(code) || code.Length > 4096)
            return Task.FromResult(ConfirmationResult.Invalid);
        Link link;
        try
        {
            link = JsonSerializer.Deserialize<Link>(_links.Unprotect(code))!;
        }
        catch (CryptographicException)
        {
            return Task.FromResult(ConfirmationResult.Invalid);
        }

        return WithAccountAsync(link.Email, user =>
        {
            if (user?.Id != link.Subject || user.ConfirmationGeneration != link.Generation ||
                user.Email != link.Email)
                return ConfirmationResult.Invalid;
            if (user.EmailConfirmed)
                return ConfirmationResult.AlreadyConfirmed;
            if (clock.GetUtcNow() >= link.Issued.AddHours(24))
                return ConfirmationResult.Expired;
            user.EmailConfirmed = true;
            return ConfirmationResult.Confirmed;
        }, ct);
    }

    public async Task<PasswordResult> CheckAsync(string email, string password, bool resend, CancellationToken ct)
        => (await CheckPasswordAsync(email, password, resend, ct)).Result;

    public Task<PasswordCheck> CheckSignInAsync(string email, string password, CancellationToken ct)
        => CheckPasswordAsync(email, password, resend: false, ct);

    private Task<PasswordCheck> CheckPasswordAsync(string email, string password, bool resend, CancellationToken ct)
    {
        Guid requestId = Guid.NewGuid();
        return WithAccountAsync(email, user =>
        {
            var now = clock.GetUtcNow();
            if (user?.RegistrationConsentUtc is null || user.LockoutEnd > now || user.PasswordHash is null)
                return new PasswordCheck(PasswordResult.Failed);

            if (users.PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, password)
                == PasswordVerificationResult.Failed)
            {
                if (++user.AccessFailedCount >= 5)
                {
                    user.LockoutEnd = now.AddMinutes(15);
                    user.AccessFailedCount = 0;
                    db.RegistrationMail.Add(new RegistrationMail
                    {
                        Id = requestId, Recipient = user.Email!, Kind = RegistrationMailKind.Lockout, NextAttemptUtc = now
                    });
                }
                return new PasswordCheck(PasswordResult.Failed);
            }

            user.AccessFailedCount = 0;
            if (user.EmailConfirmed)
            {
                if (resend) return new PasswordCheck(PasswordResult.Failed);
                user.SessionVersion ??= Guid.NewGuid();
                return new PasswordCheck(PasswordResult.Accepted, user.Id, user.SessionVersion);
            }
            if (!resend)
                return new PasswordCheck(PasswordResult.NeedsConfirmation);
            QueueConfirmation(user, requestId);
            return new PasswordCheck(PasswordResult.Sent);
        }, ct);
    }

    public async Task<Guid?> RotateSessionAsync(string subjectId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(subjectId))
            return null;

        Guid? nextVersion = await db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(token);
            IQueryable<ApplicationUser> accounts = db.Users;
            if (db.Database.IsSqlServer())
                accounts = db.Users.FromSqlRaw("SELECT * FROM [AspNetUsers] WITH (UPDLOCK)");
            ApplicationUser? account = await accounts.SingleOrDefaultAsync(u => u.Id == subjectId, token);
            if (account is not { RegistrationConsentUtc: not null })
                return (Guid?)null;

            Guid updated = Guid.NewGuid();
            while (updated == account.SessionVersion)
                updated = Guid.NewGuid();

            account.SessionVersion = updated;
            account.SecurityStamp = Guid.NewGuid().ToString();
            account.ConcurrencyStamp = Guid.NewGuid().ToString();
            await db.SaveChangesAsync(token);
            await tx.CommitAsync(token);
            return updated;
        }, ct);

        if (nextVersion is null)
            return null;

        // The rotation is committed at this point and already revokes the grants: MemberProfileService rejects
        // any code or token bound to an older version. Deleting them is cleanup, so it runs even if the caller
        // has gone away, and a failure is logged rather than reported as a failed rotation.
        try
        {
            await grants.PersistedGrants
                .Where(grant => grant.SubjectId == subjectId && grant.ClientId == MemberClient.Id)
                .ExecuteDeleteAsync(CancellationToken.None);
        }
        catch (Exception ex) when (ex is DbException or RetryLimitExceededException or InvalidOperationException)
        {
            logger.LogWarning(ex,
                "Member session rotated, but its persisted grants could not be removed ({ErrorType}).",
                ex.GetType().Name);
        }

        return nextVersion;
    }

    public async Task<bool> IsSessionActiveAsync(string? expectedIssuer, string? requestedIssuer,
        string? subjectId, string? sessionVersion, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(expectedIssuer)
            || string.IsNullOrWhiteSpace(requestedIssuer)
            || !string.Equals(expectedIssuer.TrimEnd('/'), requestedIssuer.TrimEnd('/'), StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(subjectId)
            || !Guid.TryParse(sessionVersion, out Guid parsedVersion)
            || parsedVersion == Guid.Empty)
            return false;

        var state = await db.Users.AsNoTracking()
            .Where(u => u.Id == subjectId)
            .Select(u => new { u.EmailConfirmed, u.RegistrationConsentUtc, u.SessionVersion, u.Email, u.LockoutEnd })
            .SingleOrDefaultAsync(ct);

        return state is { RegistrationConsentUtc: not null, EmailConfirmed: true, Email.Length: > 0 }
            && state.SessionVersion == parsedVersion
            && !(state.LockoutEnd > clock.GetUtcNow());
    }

    // Serialize password attempts and link transitions, including across identity host instances.
    private Task<T> WithAccountAsync<T>(string email, Func<ApplicationUser?, T> action, CancellationToken ct)
        => db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(token);
            string? normalized = users.NormalizeEmail(email.Trim());
            IQueryable<ApplicationUser> accounts = db.Users;
            if (db.Database.IsSqlServer())
                accounts = db.Users.FromSqlRaw("SELECT * FROM [AspNetUsers] WITH (UPDLOCK)");
            var account = await accounts.SingleOrDefaultAsync(u => u.NormalizedEmail == normalized, token);
            T result = action(account);
            if (account != null && db.Entry(account).State == EntityState.Modified)
                account.ConcurrencyStamp = Guid.NewGuid().ToString();
            await db.SaveChangesAsync(token);
            await tx.CommitAsync(token);
            return result;
        }, ct);
}
