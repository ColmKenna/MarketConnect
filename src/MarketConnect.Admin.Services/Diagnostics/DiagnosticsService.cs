using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.Models;
using Duende.IdentityServer.Services;
using MarketConnect.Admin.Services.Users;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace MarketConnect.Admin.Services.Diagnostics;

public class DiagnosticsService(
    IIdentityDiagnosticsStore identityStore,
    ConfigurationDbContext configurationDbContext,
    PersistedGrantDbContext persistedGrantDbContext,
    IKeyMaterialService keyMaterialService,
    ReservedClaimTypePolicy reservedClaimTypes,
    ILogger<DiagnosticsService> logger) : IDiagnosticsService
{
    private readonly ConfigurationDbContext _configurationDbContext = configurationDbContext;
    private readonly IIdentityDiagnosticsStore _identityStore = identityStore;
    private readonly IKeyMaterialService _keyMaterialService = keyMaterialService;
    private readonly ILogger<DiagnosticsService> _logger = logger;
    private readonly PersistedGrantDbContext _persistedGrantDbContext = persistedGrantDbContext;
    private readonly ReservedClaimTypePolicy _reservedClaimTypes = reservedClaimTypes;

    public async Task<DiagnosticsModel> GetDiagnosticsAsync(CancellationToken cancellationToken = default)
    {
        Task<(StoreHealthStatus Health, List<ReservedClaimHolder> Holders)> identityTask =
            CheckIdentityFullAsync(cancellationToken);
        Task<StoreHealthStatus> configurationTask =
            CheckStoreAsync("Configuration Store", _configurationDbContext.Database.CanConnectAsync, _logger,
                cancellationToken);
        Task<StoreHealthStatus> operationalTask =
            CheckStoreAsync("Operational Store", _persistedGrantDbContext.Database.CanConnectAsync, _logger,
                cancellationToken);
        Task<(string? SigningKeyId, string? SigningAlgorithm, List<SigningKeySummary> ValidationKeys)> keyMaterialTask =
            LoadKeyMaterialFullAsync(cancellationToken);

        await Task.WhenAll(identityTask, configurationTask, operationalTask, keyMaterialTask);

        (StoreHealthStatus identityHealth, List<ReservedClaimHolder> reservedClaimHolders) = await identityTask;
        StoreHealthStatus configurationHealth = await configurationTask;
        StoreHealthStatus operationalHealth = await operationalTask;
        (string? signingKeyId, string? signingAlgorithm, List<SigningKeySummary> validationKeys) =
            await keyMaterialTask;

        return new DiagnosticsModel
        {
            StoreHealth = [identityHealth, configurationHealth, operationalHealth],
            SigningKeyId = signingKeyId,
            SigningAlgorithm = signingAlgorithm,
            ActiveValidationKeys = validationKeys,
            ReservedClaimHolders = reservedClaimHolders
        };
    }

    public async Task<DiagnosticsSummaryModel> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        Task<(StoreHealthStatus Health, int ReservedClaimHolderCount)> identityTask =
            CheckIdentitySummaryAsync(cancellationToken);
        Task<StoreHealthStatus> configurationTask =
            CheckStoreAsync("Configuration Store", _configurationDbContext.Database.CanConnectAsync, _logger,
                cancellationToken);
        Task<StoreHealthStatus> operationalTask =
            CheckStoreAsync("Operational Store", _persistedGrantDbContext.Database.CanConnectAsync, _logger,
                cancellationToken);
        Task<(string? SigningKeyId, string? SigningAlgorithm)> keyMaterialTask =
            LoadSigningCredentialAsync(cancellationToken);

        await Task.WhenAll(identityTask, configurationTask, operationalTask, keyMaterialTask);

        (StoreHealthStatus identityHealth, int reservedClaimHolderCount) = await identityTask;
        StoreHealthStatus configurationHealth = await configurationTask;
        StoreHealthStatus operationalHealth = await operationalTask;
        (string? signingKeyId, _) = await keyMaterialTask;

        return new DiagnosticsSummaryModel
        {
            StoreHealth = [identityHealth, configurationHealth, operationalHealth],
            SigningKeyId = signingKeyId,
            ReservedClaimHolderCount = reservedClaimHolderCount
        };
    }

    private async Task<(StoreHealthStatus Health, List<ReservedClaimHolder> Holders)> CheckIdentityFullAsync(
        CancellationToken cancellationToken)
    {
        // Keep ApplicationDbContext operations strictly sequential within this branch.
        StoreHealthStatus health =
            await CheckStoreAsync("Identity Store", _identityStore.CanConnectAsync, _logger, cancellationToken);

        List<ReservedClaimHolder> holders;
        try
        {
            holders = await FindReservedClaimHoldersAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to query reserved claim holders.");
            holders = [];
        }

        return (health, holders);
    }

    private async Task<(StoreHealthStatus Health, int ReservedClaimHolderCount)> CheckIdentitySummaryAsync(
        CancellationToken cancellationToken)
    {
        // Keep ApplicationDbContext operations strictly sequential within this branch.
        StoreHealthStatus health =
            await CheckStoreAsync("Identity Store", _identityStore.CanConnectAsync, _logger, cancellationToken);

        int count;
        try
        {
            count = await CountReservedClaimHoldersAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to count reserved claim holders.");
            count = 0;
        }

        return (health, count);
    }

    private async Task<(string? SigningKeyId, string? SigningAlgorithm)> LoadSigningCredentialAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            SigningCredentials? signingCredential =
                await _keyMaterialService.GetSigningCredentialsAsync(null, cancellationToken);
            return (signingCredential?.Key.KeyId, signingCredential?.Algorithm);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load signing credentials from key material service.");
            return ("(error)", "(error)");
        }
    }

    private async Task<(string? SigningKeyId, string? SigningAlgorithm, List<SigningKeySummary> ValidationKeys)>
        LoadKeyMaterialFullAsync(CancellationToken cancellationToken)
    {
        // Keep IKeyMaterialService operations sequential within this branch.
        (string? signingKeyId, string? signingAlgorithm) = await LoadSigningCredentialAsync(cancellationToken);

        List<SigningKeySummary> validationKeys;
        try
        {
            IReadOnlyCollection<SecurityKeyInfo> keys =
                await _keyMaterialService.GetValidationKeysAsync(cancellationToken);
            validationKeys = keys
                .Select(k => new SigningKeySummary
                {
                    KeyId = k.Key.KeyId ?? "(unknown)",
                    Algorithm = k.SigningAlgorithm,
                    IsX509Certificate = k.Key is X509SecurityKey
                })
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load validation keys from key material service.");
            validationKeys = [];
        }

        return (signingKeyId, signingAlgorithm, validationKeys);
    }

    /// <summary>
    ///     Reports user claims whose type the admin claim editor refuses to create — claims written
    ///     before that guard existed, or outside the admin UI.
    /// </summary>
    /// <remarks>
    ///     The reserved check is ordinal case-insensitive with a prefix rule, which no provider
    ///     translates to SQL reliably (SQLite compares strings case-sensitively by default, SQL Server
    ///     follows the column collation). So the distinct claim types are read first — a small set
    ///     whatever the row count — filtered in memory against the authoritative policy, and only the
    ///     matching types are then fetched with their holders.
    /// </remarks>
    private async Task<List<ReservedClaimHolder>> FindReservedClaimHoldersAsync(CancellationToken cancellationToken)
    {
        List<string> reservedClaimTypes = await GetReservedClaimTypesAsync(cancellationToken);

        if (reservedClaimTypes.Count == 0)
            return new List<ReservedClaimHolder>();

        IReadOnlyList<ReservedClaimHolder> holders =
            await _identityStore.GetClaimHoldersAsync(reservedClaimTypes, cancellationToken);
        return holders.ToList();
    }

    private async Task<int> CountReservedClaimHoldersAsync(CancellationToken cancellationToken)
    {
        List<string> reservedClaimTypes = await GetReservedClaimTypesAsync(cancellationToken);

        if (reservedClaimTypes.Count == 0)
            return 0;

        return await _identityStore.CountClaimHoldersAsync(reservedClaimTypes, cancellationToken);
    }

    private async Task<List<string>> GetReservedClaimTypesAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<string> distinctClaimTypes =
            await _identityStore.GetDistinctUserClaimTypesAsync(cancellationToken);

        return distinctClaimTypes
            .Where(t => _reservedClaimTypes.IsReserved(t))
            .ToList();
    }

    private static async Task<StoreHealthStatus> CheckStoreAsync(
        string name,
        Func<CancellationToken, Task<bool>> canConnect,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            bool connected = await canConnect(cancellationToken);
            return new StoreHealthStatus
            {
                Name = name,
                IsHealthy = connected,
                Detail = connected ? "Connected" : "Unable to connect to the store."
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Exception occurred while checking connectivity for store '{StoreName}'.", name);
            return new StoreHealthStatus
            {
                Name = name,
                IsHealthy = false,
                Detail = "An error occurred while checking store health."
            };
        }
    }
}