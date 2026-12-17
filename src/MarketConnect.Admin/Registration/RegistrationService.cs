using MarketConnect.Admin.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Admin.Registration;

public sealed class RegistrationService(
    ApplicationDbContext db,
    MemberAccess access,
    UserManager<ApplicationUser> users,
    IPasswordHasher<ApplicationUser> passwordHasher,
    TimeProvider clock,
    ILogger<RegistrationService> logger)
{
    internal const string NoticeVersion = "m1-preview-v1";

    internal async Task<bool> RegisterAsync(string fullName, string profileName, string email, string password,
        CancellationToken cancellationToken)
    {
        Guid intentId = Guid.NewGuid();
        Guid accountId = Guid.NewGuid();
        email = email.Trim();

        try
        {
            return await db.Database.CreateExecutionStrategy().ExecuteAsync(async cancellationToken =>
            {
                db.ChangeTracker.Clear();
                if (await db.RegistrationMail.AnyAsync(mail => mail.Id == intentId, cancellationToken))
                    return true;

                ApplicationUser? existing = await users.FindByEmailAsync(email);
                if (existing is not null)
                {
                    await QueueExistingAsync(existing, intentId, cancellationToken);
                    return true;
                }

                NewAccountOutcome outcome = await TryCreateAccountAsync(accountId, intentId, fullName, profileName,
                    email, password, cancellationToken);
                if (outcome != NewAccountOutcome.EmailTaken)
                    return outcome == NewAccountOutcome.Created;

                // Another registration for this email committed first. Send this request's mail to that account.
                db.ChangeTracker.Clear();
                existing = await users.FindByEmailAsync(email);
                if (existing is null)
                    return false;

                await QueueExistingAsync(existing, intentId, cancellationToken);
                return true;
            }, cancellationToken);
        }
        catch (Exception exception) when (exception is DbUpdateException or SqlException
                                                  or Microsoft.EntityFrameworkCore.Storage.RetryLimitExceededException)
        {
            logger.LogWarning("Registration storage was unavailable. The request can be retried.");
            return false;
        }
    }

    private enum NewAccountOutcome { Created, Rejected, EmailTaken }

    // One insert in its own transaction. Returning disposes the transaction, which discards a failed insert
    // before the caller resolves the account that won.
    private async Task<NewAccountOutcome> TryCreateAccountAsync(Guid accountId, Guid intentId, string fullName,
        string profileName, string email, string password, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var account = new ApplicationUser
        {
            Id = accountId.ToString(),
            UserName = $"member-{accountId:N}",
            Email = email,
            FullName = fullName.Trim(),
            ProfileNameSeed = profileName.Trim(),
            RegistrationNoticeVersion = NoticeVersion,
            RegistrationConsentUtc = clock.GetUtcNow(),
            SessionVersion = Guid.NewGuid()
        };
        // The registration page validates the member password policy before invoking this
        // internal service. Staff creation continues to use Identity's staff password policy.
        account.PasswordHash = passwordHasher.HashPassword(account, password);
        try
        {
            IdentityResult result = await users.CreateAsync(account);
            if (result.Succeeded)
            {
                access.QueueConfirmation(account, intentId);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return NewAccountOutcome.Created;
            }

            if (result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateEmail)))
                return NewAccountOutcome.EmailTaken;

            logger.LogWarning("Identity rejected a new registration.");
            return NewAccountOutcome.Rejected;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // The unique index decides concurrent winners.
            return NewAccountOutcome.EmailTaken;
        }
    }

    private async Task QueueExistingAsync(ApplicationUser existing, Guid intentId, CancellationToken cancellationToken)
    {
        RegistrationMailKind kind = existing.ProfileNameSeed is null
            ? RegistrationMailKind.StaffAccountRecovery
            : existing.EmailConfirmed ? RegistrationMailKind.AccountRecovery : RegistrationMailKind.ConfirmationReminder;
        Enqueue(intentId, existing.Email!, kind);
        await db.SaveChangesAsync(cancellationToken);
    }

    private void Enqueue(Guid intentId, string recipient, RegistrationMailKind kind)
    {
        db.RegistrationMail.Add(new RegistrationMail
        {
            Id = intentId,
            Recipient = recipient,
            Kind = kind,
            NextAttemptUtc = clock.GetUtcNow()
        });
    }
}
