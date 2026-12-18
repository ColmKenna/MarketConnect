using MarketConnect.Admin.Services.Validation;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Admin.Services.Clients;

public partial class ClientCreateService
{
    private sealed record ValidatedClientInput(
        ValidationErrorDictionary Errors,
        string? ClientId,
        string? ClientName,
        string? Description,
        List<string> RedirectUris,
        List<string> PostLogoutRedirectUris,
        List<string> CorsOrigins,
        List<string> GrantTypes,
        List<string> Scopes,
        HashSet<string> ValidSystemScopes);

    private async Task<ValidatedClientInput> ValidateCreateInputAsync(ClientCreateInputModel input,
        CancellationToken cancellationToken)
    {
        var errors = new ValidationErrorDictionary();

        var (clientId, clientName, description) = ValidateBasics(input, errors);

        List<string> redirectUris = TrimDistinct(input.RedirectUris);
        string? invalidRedirectUri = redirectUris.FirstOrDefault(uri =>
            !UriValidationHelper.IsValidHttpOrHttpsUri(uri, ValidationConstants.MaxClientRedirectUriLength));
        if (invalidRedirectUri is not null)
            errors.AddError("RedirectUris",
                $"Redirect URI '{invalidRedirectUri}' must be an absolute HTTP or HTTPS URL.");

        List<string> postLogoutUris = TrimDistinct(input.PostLogoutRedirectUris);
        string? invalidPostLogoutUri = postLogoutUris.FirstOrDefault(uri =>
            !UriValidationHelper.IsValidHttpOrHttpsUri(uri, ValidationConstants.MaxClientPostLogoutRedirectUriLength));
        if (invalidPostLogoutUri is not null)
            errors.AddError("PostLogoutRedirectUris",
                $"Post-logout redirect URI '{invalidPostLogoutUri}' must be an absolute HTTP or HTTPS URL.");

        List<string> corsOrigins = NormalizeCorsOrigins(input.CorsOrigins, errors);

        List<string> grantTypes = TrimDistinct(input.GrantTypes);
        if (grantTypes.Any(grantType => grantType.Length > ValidationConstants.MaxGrantTypeLength))
            errors.AddError("GrantTypes",
                $"Grant types cannot exceed {ValidationConstants.MaxGrantTypeLength} characters.");

        // Validate scopes against the durable resource sets. Never invent fallback scopes:
        // a name absent from both stores must be rejected rather than becoming active later.
        var validSystemScopes =
            new HashSet<string>(await GetAvailableScopesAsync(cancellationToken), StringComparer.Ordinal);

        List<string> scopes = TrimDistinct(input.AllowedScopes);
        if (scopes.Any(scope => scope.Length > ValidationConstants.MaxScopeNameLength))
            errors.AddError("AllowedScopes",
                $"Scopes cannot exceed {ValidationConstants.MaxScopeNameLength} characters.");
        else
        {
            string? unknownScope = scopes.FirstOrDefault(scope => !validSystemScopes.Contains(scope));
            if (unknownScope is not null)
                errors.AddError("AllowedScopes",
                    $"Scope '{unknownScope}' is not a valid API scope or identity resource.");
        }

        return new ValidatedClientInput(errors, clientId, clientName, description, redirectUris, postLogoutUris,
            corsOrigins, grantTypes, scopes, validSystemScopes);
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
                errors.AddError("CorsOrigins",
                    $"CORS origin '{origin}' must contain only an HTTP or HTTPS scheme, host, and optional port.");
                break;
            }

            if (!normalizedOrigins.Contains(normalizedOrigin, StringComparer.OrdinalIgnoreCase))
                normalizedOrigins.Add(normalizedOrigin);
        }

        return normalizedOrigins;
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        string message = exception.InnerException?.Message ?? exception.Message;
        bool isClientIdConstraint = message.Contains("IX_Clients_ClientId", StringComparison.OrdinalIgnoreCase)
                                    || message.Contains("Clients.ClientId", StringComparison.OrdinalIgnoreCase);

        return isClientIdConstraint && UniqueConstraintViolationDetector.IsUniqueConstraintViolation(exception);
    }

    private static (string? Id, string? Name, string? Description) ValidateBasics(
        ClientCreateInputModel input, ValidationErrorDictionary errors)
    {
        string? clientId = input.ClientId?.Trim();
        if (string.IsNullOrWhiteSpace(clientId))
            errors.AddError("ClientId", "Client ID is required.");
        else if (clientId.Length > ValidationConstants.MaxClientIdLength)
            errors.AddError("ClientId", $"Client ID cannot exceed {ValidationConstants.MaxClientIdLength} characters.");

        string? clientName = input.ClientName?.Trim();
        if (string.IsNullOrWhiteSpace(clientName))
            errors.AddError("ClientName", "Client Name is required.");
        else if (clientName.Length > ValidationConstants.MaxNameLength)
            errors.AddError("ClientName", $"Client Name cannot exceed {ValidationConstants.MaxNameLength} characters.");

        string? description = input.Description?.Trim();
        if (description is not null && description.Length > ValidationConstants.MaxDescriptionLength)
            errors.AddError("Description",
                $"Description cannot exceed {ValidationConstants.MaxDescriptionLength} characters.");
        return (clientId, clientName, description);
    }
}
