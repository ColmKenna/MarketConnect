using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace MarketConnect.App;

public enum MemberSessionState
{
    Active,
    Inactive,
    Unavailable
}

public readonly record struct MemberSession(string Issuer, string Subject, string SessionVersion);

public sealed class HttpMemberSessionFreshness(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    TimeProvider clock,
    ILogger<HttpMemberSessionFreshness> logger) : IDisposable
{
    private static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan TotalTimeout = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan TokenRefreshMargin = TimeSpan.FromSeconds(60);

    // One retry: after a 401 with a freshly fetched token, or after a server error or fault if budget remains.
    private const int MaxCheckAttempts = 2;

    private readonly SemaphoreSlim tokenGate = new(1, 1);
    private string? cachedToken;
    private DateTimeOffset tokenExpiresUtc = DateTimeOffset.MinValue;

    public async Task<MemberSessionState> CheckAsync(MemberSession session, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string? authority = configuration["Identity:Authority"]?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(authority))
            return MemberSessionState.Unavailable;

        using var totalCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        totalCts.CancelAfter(TotalTimeout);

        bool forceRefreshToken = false;
        for (int attempt = 0; attempt < MaxCheckAttempts; attempt++)
        {
            string? bearer = await GetClientTokenAsync(authority, forceRefreshToken, totalCts.Token, cancellationToken);
            if (bearer == null)
                return MemberSessionState.Unavailable;

            using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(totalCts.Token);
            attemptCts.CancelAfter(AttemptTimeout);

            try
            {
                HttpClient client = httpClientFactory.CreateClient(MemberAuthentication.FreshnessClientName);
                using HttpRequestMessage request = CreateCheckRequest(authority, session, bearer);
                using HttpResponseMessage response = await client.SendAsync(request, attemptCts.Token);
                // A rejected bearer may only mean the cached token was revoked, so fetch a new one once.
                if (response.StatusCode == HttpStatusCode.Unauthorized && !forceRefreshToken)
                {
                    forceRefreshToken = true;
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("Member session check returned HTTP {StatusCode}.", (int)response.StatusCode);
                    if ((int)response.StatusCode >= 500 && CanRetry(attempt))
                        continue;
                    return MemberSessionState.Unavailable;
                }

                return await ReadVerdictAsync(response, attemptCts.Token);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
            {
                logger.LogWarning("Member session check unavailable ({ErrorType}).", ex.GetType().Name);
                if (CanRetry(attempt))
                    continue;
                return MemberSessionState.Unavailable;
            }
        }

        return MemberSessionState.Unavailable;

        bool CanRetry(int attempt) => attempt == 0 && !totalCts.IsCancellationRequested;
    }

    private static HttpRequestMessage CreateCheckRequest(string authority, MemberSession session, string bearer)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"{authority}/connect/member-session-check")
        {
            Content = JsonContent.Create(new
            {
                issuer = session.Issuer,
                subject = session.Subject,
                sessionVersion = session.SessionVersion
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return request;
    }

    private async Task<string?> GetClientTokenAsync(
        string authority,
        bool forceRefresh,
        CancellationToken budgetToken,
        CancellationToken callerToken)
    {
        if (!forceRefresh && UnexpiredCachedToken() is { } existing)
            return existing;

        try
        {
            await tokenGate.WaitAsync(budgetToken);
        }
        catch (OperationCanceledException) when (!callerToken.IsCancellationRequested)
        {
            // The check's budget ran out while another request was fetching the token: an outage, not an error.
            logger.LogWarning("Member session token request timed out waiting for a token refresh.");
            return null;
        }

        try
        {
            // Another caller may have refreshed the token while this one waited for the gate.
            if (!forceRefresh && UnexpiredCachedToken() is { } current)
                return current;

            if (forceRefresh)
            {
                cachedToken = null;
                tokenExpiresUtc = DateTimeOffset.MinValue;
            }

            string? clientSecret = configuration["Identity:ClientSecret"];
            if (string.IsNullOrWhiteSpace(clientSecret))
                return null;

            using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(budgetToken);
            attemptCts.CancelAfter(AttemptTimeout);

            try
            {
                HttpClient client = httpClientFactory.CreateClient(MemberAuthentication.FreshnessClientName);
                using FormUrlEncodedContent form = CreateTokenRequestForm(clientSecret);
                using HttpResponseMessage response = await client.PostAsync(
                    $"{authority}/connect/token", form, attemptCts.Token);
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("Member session token request returned HTTP {StatusCode}.", (int)response.StatusCode);
                    return null;
                }

                var tokenResponse = await response.Content.ReadFromJsonAsync<TokenResponse>(attemptCts.Token);
                if (string.IsNullOrWhiteSpace(tokenResponse?.AccessToken))
                    return null;

                CacheToken(tokenResponse.AccessToken, tokenResponse.ExpiresIn);
                return tokenResponse.AccessToken;
            }
            catch (OperationCanceledException) when (callerToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
            {
                logger.LogWarning("Member session token request failed ({ErrorType}).", ex.GetType().Name);
                return null;
            }
        }
        finally
        {
            tokenGate.Release();
        }
    }

    private string? UnexpiredCachedToken() =>
        Volatile.Read(ref cachedToken) is { } token && clock.GetUtcNow() < tokenExpiresUtc ? token : null;

    // The token is treated as expired a margin before its real expiry, and never earlier than now.
    private void CacheToken(string accessToken, int expiresInSeconds)
    {
        DateTimeOffset now = clock.GetUtcNow();
        TimeSpan lifetime = TimeSpan.FromSeconds(Math.Max(0, expiresInSeconds));
        DateTimeOffset expiry = now.Add(lifetime) - TokenRefreshMargin;
        tokenExpiresUtc = expiry > now ? expiry : now;
        Volatile.Write(ref cachedToken, accessToken);
    }

    private static FormUrlEncodedContent CreateTokenRequestForm(string clientSecret) =>
        new(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = "marketconnect-member",
            ["client_secret"] = clientSecret,
            ["scope"] = "member_session_freshness"
        });

    public void Dispose() => tokenGate.Dispose();

    private sealed record CheckResponse(bool? Active);

    private sealed class TokenResponse
    {
        public string? access_token { get; init; }
        public int expires_in { get; init; }
        public string? AccessToken => access_token;
        public int ExpiresIn => expires_in;
    }

    private async Task<MemberSessionState> ReadVerdictAsync(HttpResponseMessage response, CancellationToken ct)
    {
        // Only an explicit verdict may end the session. A success response without one (empty body,
        // null, or no boolean "active") is a fault in the check, so it is reported as an outage.
        var payload = await response.Content.ReadFromJsonAsync<CheckResponse>(ct);
        if (payload?.Active is not { } active)
        {
            logger.LogWarning("Member session check returned a response without an active verdict.");
            return MemberSessionState.Unavailable;
        }

        return active ? MemberSessionState.Active : MemberSessionState.Inactive;
    }
}
