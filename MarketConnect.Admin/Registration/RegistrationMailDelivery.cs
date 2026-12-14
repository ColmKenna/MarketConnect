using System.Net.Mail;
using MarketConnect.Admin.Data;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Admin.Registration;

public interface IRegistrationMailSender
{
    Task SendAsync(RegistrationMail mail, CancellationToken cancellationToken);
}

public sealed class LocalRegistrationMailSender(IConfiguration configuration) : IRegistrationMailSender
{
    public async Task SendAsync(RegistrationMail mail, CancellationToken cancellationToken)
    {
        var endpoint = new Uri(configuration["Registration:MailEndpoint"]
                               ?? throw new InvalidOperationException("Set the local registration mail endpoint."));
        if (!endpoint.IsLoopback || endpoint.Port <= 0)
            throw new InvalidOperationException("The registration preview mail endpoint must be local.");

        (string subject, string body) = mail.Kind switch
        {
            RegistrationMailKind.Confirmation => ("Confirm your MarketConnect email",
                $"Confirm your email within 24 hours: {configuration["Registration:Authority"] ?? "https://localhost:5001"}/Account/ConfirmEmail?code={mail.ConfirmationToken}"),
            RegistrationMailKind.Lockout => ("MarketConnect sign-in temporarily locked",
                "After five failed attempts, sign-in is locked for 15 minutes. If this was unexpected, contact support."),
            RegistrationMailKind.ConfirmationReminder => ("Your MarketConnect confirmation email",
                "Use the original confirmation email if you still have it. This reminder does not replace your link."),
            RegistrationMailKind.AccountRecovery => ("MarketConnect account help",
                $"Sign in with your original credentials at {configuration["Clients:MemberUri"] ?? "https://localhost:5010"}/. Contact support if you have forgotten your password."),
            RegistrationMailKind.StaffAccountRecovery => ("MarketConnect account help",
                "For help accessing your existing account, contact your MarketConnect administrator through your usual support channel."),
            _ => throw new ArgumentOutOfRangeException(nameof(mail))
        };
        using var message = new MailMessage("registration@marketconnect.test", mail.Recipient, subject, body);
        message.Headers.Add("Message-ID", $"<{mail.Id:N}@marketconnect.test>");
        using var smtp = new SmtpClient(endpoint.Host, endpoint.Port);
        await smtp.SendMailAsync(message, cancellationToken);
    }
}

public sealed class RegistrationMailDelivery(
    ApplicationDbContext db,
    IRegistrationMailSender sender,
    TimeProvider clock,
    ILogger<RegistrationMailDelivery> logger)
{
    public async Task<bool> DeliverNextAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = clock.GetUtcNow();
        RegistrationMail? mail = await db.RegistrationMail.AsNoTracking()
            .Where(item => item.DeliveredUtc == null && item.NextAttemptUtc <= now)
            .OrderBy(item => item.NextAttemptUtc)
            .ThenBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (mail is null)
            return false;

        // Claim the row before sending. If the process stops, it becomes available again.
        IQueryable<RegistrationMail> pending = db.RegistrationMail
            .Where(item => item.Id == mail.Id && item.DeliveredUtc == null);
        DateTimeOffset leaseUntil = now.AddMinutes(2);
        int claimed = await pending.Where(item => item.NextAttemptUtc <= now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.NextAttemptUtc, leaseUntil),
                cancellationToken);
        if (claimed == 0)
            return false;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            await sender.SendAsync(mail, timeout.Token);
        }
        catch (Exception exception) when (exception is SmtpException or TimeoutException or OperationCanceledException
                                          && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Registration mail delivery failed for intent {IntentId}. It will retry.", mail.Id);
            return true;
        }

        await pending.Where(item => item.NextAttemptUtc == leaseUntil)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.DeliveredUtc, clock.GetUtcNow()),
                cancellationToken);
        return true;
    }
}

public sealed class RegistrationMailWorker(
    IServiceScopeFactory scopes,
    ILogger<RegistrationMailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using AsyncServiceScope scope = scopes.CreateAsyncScope();
                if (await scope.ServiceProvider.GetRequiredService<RegistrationMailDelivery>()
                        .DeliverNextAsync(stoppingToken))
                    continue;
            }
            catch (Exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Registration mail queue processing could not complete. It will retry.");
            }

            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }
}
