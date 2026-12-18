using System.Data;
using Duende.IdentityServer.EntityFramework.Entities;
using Duende.IdentityServer.EntityFramework.Mappers;
using MarketConnect.Admin.Services.AuditLogs;
using MarketConnect.Admin.Services.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Client = Duende.IdentityServer.EntityFramework.Entities.Client;

namespace MarketConnect.Admin.Services.Clients;

public partial class ClientDetailsService
{
    public async Task<ClientAuthenticationModel?> GetClientAuthenticationAsync(ClientId clientId,
        CancellationToken cancellationToken = default)
    {
        if (clientId.IsEmpty)
            return null;

        Client? client = await _configurationDbContext.Clients
            .AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.AllowedGrantTypes)
            .Include(c => c.RedirectUris)
            .Include(c => c.PostLogoutRedirectUris)
            .Include(c => c.AllowedCorsOrigins)
            .Include(c => c.Properties)
            .FirstOrDefaultAsync(c => c.ClientId == clientId.Value, cancellationToken);

        if (client is null)
            return null;

        var grantTypes = client.AllowedGrantTypes.Select(g => g.GrantType).OrderBy(g => g, StringComparer.Ordinal)
            .ToList();
        (bool hasDrifted, string? driftDetails) = EvaluatePresetDrift(client, grantTypes);

        return new ClientAuthenticationModel
        {
            ClientId = ClientId.Create(client.ClientId),
            ClientName = string.IsNullOrWhiteSpace(client.ClientName) ? client.ClientId : client.ClientName,
            RequirePkce = client.RequirePkce,
            RequireClientSecret = client.RequireClientSecret,
            GrantTypes = grantTypes,
            RedirectUris = client.RedirectUris.OrderBy(u => u.Id).Select(u => u.RedirectUri).ToList(),
            PostLogoutRedirectUris = client.PostLogoutRedirectUris.OrderBy(u => u.Id)
                .Select(u => u.PostLogoutRedirectUri).ToList(),
            AllowedCorsOrigins = client.AllowedCorsOrigins.OrderBy(o => o.Id).Select(o => o.Origin).ToList(),
            FrontChannelLogoutUri = client.FrontChannelLogoutUri,
            FrontChannelLogoutSessionRequired = client.FrontChannelLogoutSessionRequired,
            BackChannelLogoutUri = client.BackChannelLogoutUri,
            BackChannelLogoutSessionRequired = client.BackChannelLogoutSessionRequired,
            HasDrifted = hasDrifted,
            DriftDetails = driftDetails
        };
    }

    public Task<AdminMutationResult> UpdateClientAuthenticationAsync(ClientId clientId,
        ClientAuthenticationInputModel input, CancellationToken cancellationToken = default) =>
        _auditWriter.ExecuteAuditedAsync(
            AuditCategory.Client,
            AuditAction.UpdateAuthentication,
            clientId.Value,
            clientId.Value,
            () => UpdateClientAuthenticationCoreAsync(clientId.Value, input, cancellationToken),
            cancellationToken);

    private async Task<AdminMutationResult> UpdateClientAuthenticationCoreAsync(string clientId,
        ClientAuthenticationInputModel input, CancellationToken cancellationToken = default)
    {
        clientId = clientId?.Trim() ?? string.Empty;
        AuthenticationSettings settings = ValidateAuthenticationInput(clientId, input);
        if (settings.Errors.HasErrors)
            return await DenyAuthenticationValidationFailureAsync(clientId, settings.Errors, cancellationToken);

        var outcome = AdminMutationResult.NotFoundResult();
        string targetName = clientId;
        try
        {
            IExecutionStrategy strategy = _configurationDbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                _configurationDbContext.ChangeTracker.Clear();
                await using IDbContextTransaction transaction =
                    await _configurationDbContext.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable, cancellationToken);
                Client? client = await LoadCompleteClientAsync(clientId, false, cancellationToken);
                if (client is null)
                {
                    outcome = AdminMutationResult.NotFoundResult();
                    await transaction.RollbackAsync(cancellationToken);
                    return;
                }

                targetName = client.ClientName ?? clientId;
                string? validationError =
                    await ValidateClientAsync(ProposeAuthenticationChange(client, settings), cancellationToken);
                if (validationError is not null)
                {
                    outcome = AdminMutationResult.ValidationFailure("Input.GrantTypes", validationError);
                    await transaction.RollbackAsync(cancellationToken);
                    return;
                }

                ApplyAuthenticationSettings(client, settings);
                await _configurationDbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                outcome = AdminMutationResult.Success();
            });
        }
        catch (Exception ex)
        {
            await _auditWriter.AuditFailedAsync(AuditCategory.Client, AuditAction.UpdateAuthentication, clientId,
                clientId, ex, cancellationToken);
            throw;
        }

        if (!outcome.Succeeded)
            return await DenyAuthenticationFailedAsync(clientId, targetName, outcome, cancellationToken);

        await _auditWriter.WriteAsync(new AdminAuditEvent(
            AuditCategory.Client, AuditAction.UpdateAuthentication, AuditOutcome.Succeeded, AuditReasonCode.Succeeded,
            clientId, targetName, Details: "Updated authentication settings"), cancellationToken);
        return outcome;
    }

    private sealed record AuthenticationSettings(
        ValidationErrorDictionary Errors,
        ClientAuthenticationInputModel Input,
        List<string> GrantTypes,
        List<string> RedirectUris,
        List<string> PostLogoutRedirectUris,
        List<string> CorsOrigins);

    private static AuthenticationSettings ValidateAuthenticationInput(string clientId,
        ClientAuthenticationInputModel? input)
    {
        var errors = new ValidationErrorDictionary();
        if (clientId.Length == 0) errors.AddError("Id", "Client ID is required.");

        if (input is null)
        {
            errors.AddError("Input", "Authentication settings are required.");
            input = new ClientAuthenticationInputModel();
        }

        List<string> grantTypes = TrimDistinct(input.GrantTypes);
        if (grantTypes.Count == 0)
            errors.AddError("Input.GrantTypes", "At least one grant type must be selected.");
        else if (grantTypes.Any(grantType => grantType.Length > ValidationConstants.MaxGrantTypeLength))
            errors.AddError("Input.GrantTypes",
                $"Grant types cannot exceed {ValidationConstants.MaxGrantTypeLength} characters.");

        List<string> redirectUris = TrimDistinct(input.RedirectUris);
        if (redirectUris.Any(uri =>
                !UriValidationHelper.IsValidHttpOrHttpsUri(uri, ValidationConstants.MaxClientRedirectUriLength)))
            errors.AddError("Input.RedirectUris",
                "Each Redirect URI must be an absolute HTTP or HTTPS URL within the configured length limit.");

        List<string> postLogoutUris = TrimDistinct(input.PostLogoutRedirectUris);
        if (postLogoutUris.Any(uri =>
                !UriValidationHelper.IsValidHttpOrHttpsUri(uri,
                    ValidationConstants.MaxClientPostLogoutRedirectUriLength)))
            errors.AddError("Input.PostLogoutRedirectUris",
                "Each Post-Logout Redirect URI must be an absolute HTTP or HTTPS URL within the configured length limit.");

        List<string> corsOrigins = NormalizeCorsOrigins(input.CorsOrigins, errors);

        if (!string.IsNullOrWhiteSpace(input.FrontChannelLogoutUri) &&
            !UriValidationHelper.IsValidHttpOrHttpsUri(input.FrontChannelLogoutUri,
                ValidationConstants.MaxLogoutUriLength))
            errors.AddError("Input.FrontChannelLogoutUri",
                "Front-channel logout URI must be an absolute HTTP or HTTPS URL within the configured length limit.");

        if (!string.IsNullOrWhiteSpace(input.BackChannelLogoutUri) &&
            !UriValidationHelper.IsValidHttpOrHttpsUri(input.BackChannelLogoutUri,
                ValidationConstants.MaxLogoutUriLength))
            errors.AddError("Input.BackChannelLogoutUri",
                "Back-channel logout URI must be an absolute HTTP or HTTPS URL within the configured length limit.");

        return new AuthenticationSettings(errors, input, grantTypes, redirectUris, postLogoutUris, corsOrigins);
    }

    private static List<string> TrimDistinct(IEnumerable<string>? values) =>
        values?
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList() ?? [];

    // Origins are compared case-insensitively after normalization; the first invalid origin stops the check.
    private static List<string> NormalizeCorsOrigins(IEnumerable<string>? origins, ValidationErrorDictionary errors)
    {
        var normalizedOrigins = new List<string>();
        IEnumerable<string> trimmedOrigins = origins?
            .Where(origin => !string.IsNullOrWhiteSpace(origin))
            .Select(origin => origin.Trim()) ?? [];

        foreach (string origin in trimmedOrigins)
        {
            if (!UriValidationHelper.TryNormalizeCorsOrigin(origin, ValidationConstants.MaxClientCorsOriginLength,
                    out string normalizedOrigin))
            {
                errors.AddError("Input.CorsOrigins",
                    "Each CORS Origin must contain only an HTTP or HTTPS scheme, host, and optional port.");
                break;
            }

            if (!normalizedOrigins.Contains(normalizedOrigin, StringComparer.OrdinalIgnoreCase))
                normalizedOrigins.Add(normalizedOrigin);
        }

        return normalizedOrigins;
    }

    // The configuration validator checks the client as it would be after the change, before the entity is touched.
    private static Duende.IdentityServer.Models.Client ProposeAuthenticationChange(Client client,
        AuthenticationSettings settings)
    {
        Duende.IdentityServer.Models.Client proposed = client.ToModel();
        proposed.RequirePkce = settings.Input.RequirePkce;
        proposed.RequireClientSecret = settings.Input.RequireClientSecret;
        proposed.AllowedGrantTypes = settings.GrantTypes;
        proposed.RedirectUris = settings.RedirectUris;
        proposed.PostLogoutRedirectUris = settings.PostLogoutRedirectUris;
        proposed.AllowedCorsOrigins = settings.CorsOrigins;
        proposed.FrontChannelLogoutUri = settings.Input.FrontChannelLogoutUri;
        proposed.FrontChannelLogoutSessionRequired = settings.Input.FrontChannelLogoutSessionRequired;
        proposed.BackChannelLogoutUri = settings.Input.BackChannelLogoutUri;
        proposed.BackChannelLogoutSessionRequired = settings.Input.BackChannelLogoutSessionRequired;
        return proposed;
    }

    private static void ApplyAuthenticationSettings(Client client, AuthenticationSettings settings)
    {
        client.RequirePkce = settings.Input.RequirePkce;
        client.RequireClientSecret = settings.Input.RequireClientSecret;
        ReplaceCollection(client.AllowedGrantTypes, settings.GrantTypes,
            grantType => new ClientGrantType { GrantType = grantType });
        ReplaceCollection(client.RedirectUris, settings.RedirectUris,
            uri => new ClientRedirectUri { RedirectUri = uri });
        ReplaceCollection(client.PostLogoutRedirectUris, settings.PostLogoutRedirectUris,
            uri => new ClientPostLogoutRedirectUri { PostLogoutRedirectUri = uri });
        ReplaceCollection(client.AllowedCorsOrigins, settings.CorsOrigins,
            origin => new ClientCorsOrigin { Origin = origin });
        client.FrontChannelLogoutUri = settings.Input.FrontChannelLogoutUri;
        client.FrontChannelLogoutSessionRequired = settings.Input.FrontChannelLogoutSessionRequired;
        client.BackChannelLogoutUri = settings.Input.BackChannelLogoutUri;
        client.BackChannelLogoutSessionRequired = settings.Input.BackChannelLogoutSessionRequired;
    }

    private async Task<AdminMutationResult> DenyAuthenticationValidationFailureAsync(
        string clientId, ValidationErrorDictionary errors, CancellationToken cancellationToken)
    {
        await _auditWriter.AuditDeniedAsync(AuditCategory.Client, AuditAction.UpdateAuthentication,
            AuditReasonCode.ValidationFailed, clientId, clientId,
            "Client authentication validation failed.", cancellationToken);
        return AdminMutationResult.ValidationFailure(errors);
    }

    private async Task<AdminMutationResult> DenyAuthenticationFailedAsync(
        string clientId, string targetName, AdminMutationResult outcome, CancellationToken cancellationToken)
    {
        AuditReasonCode reason = outcome.Status == AdminMutationStatus.NotFound
            ? AuditReasonCode.NotFound
            : AuditReasonCode.ValidationFailed;
        await _auditWriter.AuditDeniedAsync(AuditCategory.Client, AuditAction.UpdateAuthentication, reason, clientId,
            targetName, outcome.ErrorMessage ?? "Client authentication validation failed.", cancellationToken);
        return outcome;
    }
}