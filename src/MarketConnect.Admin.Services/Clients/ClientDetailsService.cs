using System.Data;
using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.Validation;
using MarketConnect.Admin.Services.AuditLogs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Client = Duende.IdentityServer.EntityFramework.Entities.Client;

namespace MarketConnect.Admin.Services.Clients;

public partial class ClientDetailsService(
    ConfigurationDbContext configurationDbContext,
    IAuditWriter auditWriter,
    IClientConfigurationValidator clientConfigurationValidator,
    TimeProvider timeProvider)
    : IClientOverviewService,
        IClientAuthenticationService,
        IClientPermissionsService,
        IClientSecretsService,
        IClientTokenSettingsService
{
    private const string GrantTypeAuthorizationCode = "authorization_code";
    private const string GrantTypeClientCredentials = "client_credentials";
    private const string GrantTypeHybrid = "hybrid";
    private const string GrantTypeImplicit = "implicit";
    private const string GrantTypeDeviceCode = "urn:ietf:params:oauth:grant-type:device_code";

    public const string DisabledAtPropertyKey = "admin:disabledAt";
    public const int MinimumDisabledDaysBeforeDelete = 90;
    private readonly IAuditWriter _auditWriter = auditWriter;
    private readonly IClientConfigurationValidator _clientConfigurationValidator = clientConfigurationValidator;

    private readonly ConfigurationDbContext _configurationDbContext = configurationDbContext;
    private readonly TimeProvider _timeProvider = timeProvider;

    private async Task<Client?> LoadCompleteClientAsync(
        string clientId,
        bool asNoTracking,
        CancellationToken cancellationToken)
    {
        IQueryable<Client> query = _configurationDbContext.Clients
            .AsSplitQuery()
            .Include(client => client.AllowedGrantTypes)
            .Include(client => client.RedirectUris)
            .Include(client => client.PostLogoutRedirectUris)
            .Include(client => client.AllowedCorsOrigins)
            .Include(client => client.AllowedScopes)
            .Include(client => client.ClientSecrets)
            .Include(client => client.Claims)
            .Include(client => client.IdentityProviderRestrictions)
            .Include(client => client.Properties)
            .AsQueryable();

        if (asNoTracking)
            query = query.AsNoTracking();

        return await query.FirstOrDefaultAsync(client => client.ClientId == clientId, cancellationToken);
    }

    private Task<Client?> LoadClientWithSecretsAsync(string clientId, CancellationToken cancellationToken) =>
        _configurationDbContext.Clients
            .Include(client => client.ClientSecrets)
            .FirstOrDefaultAsync(client => client.ClientId == clientId, cancellationToken);

    private Task<Client?> LoadClientWithPropertiesAsync(string clientId, CancellationToken cancellationToken) =>
        _configurationDbContext.Clients
            .Include(client => client.Properties)
            .FirstOrDefaultAsync(client => client.ClientId == clientId, cancellationToken);

    private readonly record struct TransactionMutationResult<TResult>(TResult Value, bool ShouldCommit)
    {
        public static TransactionMutationResult<TResult> Commit(TResult value) => new(value, true);
        public static TransactionMutationResult<TResult> Rollback(TResult value) => new(value, false);
    }

    private Task<TResult> ExecuteInSerializableClientTransactionAsync<TResult>(
        Func<CancellationToken, Task<Client?>> loadClientAsync,
        TResult notFoundResult,
        Func<Client, TransactionMutationResult<TResult>> mutate,
        CancellationToken cancellationToken,
        Action? onAttemptStart = null) =>
        ExecuteInSerializableClientTransactionAsync(
            loadClientAsync,
            notFoundResult,
            (client, _) => Task.FromResult(mutate(client)),
            cancellationToken,
            onAttemptStart);

    private async Task<TResult> ExecuteInSerializableClientTransactionAsync<TResult>(
        Func<CancellationToken, Task<Client?>> loadClientAsync,
        TResult notFoundResult,
        Func<Client, CancellationToken, Task<TransactionMutationResult<TResult>>> mutateAsync,
        CancellationToken cancellationToken,
        Action? onAttemptStart = null)
    {
        IExecutionStrategy strategy = _configurationDbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            onAttemptStart?.Invoke();
            _configurationDbContext.ChangeTracker.Clear();
            await using IDbContextTransaction transaction =
                await _configurationDbContext.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable, cancellationToken);

            Client? client = await loadClientAsync(cancellationToken);
            if (client is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return notFoundResult;
            }

            TransactionMutationResult<TResult> step = await mutateAsync(client, cancellationToken);
            if (!step.ShouldCommit)
            {
                await transaction.RollbackAsync(cancellationToken);
                return step.Value;
            }

            await _configurationDbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return step.Value;
        });
    }

    private async Task<string?> ValidateClientAsync(
        Duende.IdentityServer.Models.Client proposed,
        CancellationToken cancellationToken)
    {
        var validationContext = new ClientConfigurationValidationContext(proposed);
        await _clientConfigurationValidator.ValidateAsync(validationContext, cancellationToken);
        return validationContext.IsValid
            ? null
            : validationContext.ErrorMessage ?? "Invalid client configuration.";
    }

    private static void ReplaceCollection<TValue, TEntity>(
        ICollection<TEntity> target,
        IEnumerable<TValue> values,
        Func<TValue, TEntity> create)
    {
        target.Clear();
        foreach (TValue value in values) target.Add(create(value));
    }

    private Task AuditDeniedAsync(AuditAction action, AuditReasonCode reasonCode, string targetId, string targetName,
        string details, CancellationToken cancellationToken)
        => _auditWriter.WriteAsync(new AdminAuditEvent(
            AuditCategory.Client, action, AuditOutcome.Denied, reasonCode,
            targetId, targetName, Details: details), cancellationToken);

    private async Task<T> ExecuteAuditedAsync<T>(
        AuditAction action,
        string targetId,
        string targetName,
        Func<Task<T>> operation,
        CancellationToken cancellationToken)
    {
        try
        {
            return await operation();
        }
        catch (Exception ex)
        {
            await AuditFailedAsync(action, targetId, targetName, ex, cancellationToken);
            throw;
        }
    }

    private async Task AuditFailedAsync(AuditAction action, string targetId, string targetName, Exception ex,
        CancellationToken cancellationToken)
    {
        // Precedence: the innermost catch that knows the client's name wins. This marker lets it
        // claim the audit event so the outer ExecuteAuditedAsync wrapper - which only has the ID -
        // does not overwrite a named entry with an unnamed one. The wrapper remains the fallback
        // for exceptions thrown before the client is loaded. The per-operation catch blocks are
        // therefore not redundant with the wrapper; removing them downgrades TargetName on every
        // failure path.
        const string marker = "MarketConnect.Admin.Audit.Client.Failed";
        if (ex.Data.Contains(marker))
            return;

        ex.Data[marker] = true;
        await _auditWriter.WriteAsync(new AdminAuditEvent(
            AuditCategory.Client, action, AuditOutcome.Failed, AuditReasonCode.PersistenceFailure,
            targetId, targetName, Details: $"Unexpected error ({ex.GetType().Name})"), cancellationToken);
    }
}