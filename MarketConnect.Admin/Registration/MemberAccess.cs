using System.Security.Cryptography;
using System.Text.Json;
using MarketConnect.Admin.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Admin.Registration;

public enum ConfirmationResult { Invalid, Expired, AlreadyConfirmed, Confirmed }
public enum PasswordResult { Failed, NeedsConfirmation, Sent, Accepted }

public sealed class MemberAccess(ApplicationDbContext db, UserManager<ApplicationUser> users,
    IDataProtectionProvider protection, TimeProvider clock)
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

    public Task<PasswordResult> CheckAsync(string email, string password, bool resend, CancellationToken ct)
    {
        Guid requestId = Guid.NewGuid();
        return WithAccountAsync(email, user =>
        {
            var now = clock.GetUtcNow();
            if (user?.RegistrationConsentUtc is null || user.LockoutEnd > now || user.PasswordHash is null)
                return PasswordResult.Failed;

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
                return PasswordResult.Failed;
            }

            user.AccessFailedCount = 0;
            if (user.EmailConfirmed)
                return resend ? PasswordResult.Failed : PasswordResult.Accepted;
            if (!resend)
                return PasswordResult.NeedsConfirmation;
            QueueConfirmation(user, requestId);
            return PasswordResult.Sent;
        }, ct);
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
