using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

[Trait("Story", "US-0057")]
public sealed class MemberSessionFreshnessTests
{
    private static readonly MemberSession Session = new("https://identity.test", "budget-member", Guid.NewGuid().ToString("N"));

    [Theory]
    [InlineData(null, "test-secret")]
    [InlineData("https://identity.test", " ")]
    public async Task Should_ReturnUnavailableWithoutSendingRequests_When_ConfigurationIsIncomplete(
        string? authority, string secret)
    {
        using var endpoint = new SessionEndpoint(HttpStatusCode.OK, HttpStatusCode.OK);
        using var freshness = CreateChecker(endpoint, authority, secret);

        Assert.Equal(MemberSessionState.Unavailable, await freshness.CheckAsync(Session, CancellationToken.None));
        Assert.Equal(0, endpoint.TokenRequests);
        Assert.Empty(endpoint.Bearers);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, HttpStatusCode.OK, MemberSessionState.Active, 2)]
    [InlineData(HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, MemberSessionState.Unavailable, 2)]
    [InlineData(HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK, MemberSessionState.Active, 1)]
    [InlineData(HttpStatusCode.ServiceUnavailable, HttpStatusCode.BadGateway, MemberSessionState.Unavailable, 1)]
    // A 401 on the second attempt only flags a refresh. No third attempt runs, so the outcome is unavailable.
    [InlineData(HttpStatusCode.ServiceUnavailable, HttpStatusCode.Unauthorized, MemberSessionState.Unavailable, 1)]
    public async Task Should_RefreshOnlyAfterUnauthorized_When_RetryingSessionCheck(
        HttpStatusCode first, HttpStatusCode second, MemberSessionState expected, int tokenRequests)
    {
        using var endpoint = new SessionEndpoint(first, second);
        using var freshness = CreateChecker(endpoint, "https://identity.test", "test-secret");

        Assert.Equal(expected, await freshness.CheckAsync(Session, CancellationToken.None));
        Assert.Equal(tokenRequests, endpoint.TokenRequests);
        Assert.Equal(["token-1", $"token-{tokenRequests}"], endpoint.Bearers);
    }

    [Fact]
    public async Task Should_ReuseTheCachedTokenUntilSixtySecondsBeforeExpiry_When_CheckingRepeatedly()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));
        using var endpoint = new ScriptedEndpoint(expiresIn: 120);
        using var freshness = CreateChecker(endpoint, "https://identity.test/", "test-secret", clock);

        Assert.Equal(MemberSessionState.Active, await freshness.CheckAsync(Session, CancellationToken.None));
        clock.Advance(TimeSpan.FromSeconds(59));
        Assert.Equal(MemberSessionState.Active, await freshness.CheckAsync(Session, CancellationToken.None));
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(MemberSessionState.Active, await freshness.CheckAsync(Session, CancellationToken.None));

        Assert.Equal(2, endpoint.TokenRequests);
        Assert.Equal(["token-1", "token-1", "token-2"], endpoint.Bearers);
        Assert.All(endpoint.CheckUris, uri => Assert.Equal("https://identity.test/connect/member-session-check", uri));
    }

    [Fact]
    public async Task Should_RetryOnceThenReportUnavailable_When_TheCheckTimesOutOrFails()
    {
        using var endpoint = new ScriptedEndpoint(
            _ => throw new TaskCanceledException("Simulated attempt timeout."),
            _ => throw new HttpRequestException("Simulated network failure."));
        using var freshness = CreateChecker(endpoint, "https://identity.test", "test-secret");

        Assert.Equal(MemberSessionState.Unavailable, await freshness.CheckAsync(Session, CancellationToken.None));

        Assert.Equal(1, endpoint.TokenRequests);
        Assert.Equal(["token-1", "token-1"], endpoint.Bearers);
    }

    [Theory]
    [InlineData("{\"active\":false}", HttpStatusCode.OK, MemberSessionState.Inactive)]
    [InlineData("{\"active\":true}", HttpStatusCode.BadRequest, MemberSessionState.Unavailable)]
    [InlineData("{}", HttpStatusCode.OK, MemberSessionState.Unavailable)]
    public async Task Should_EndOnlyOnAnExplicitVerdict_When_TheFirstCheckAnswers(
        string body, HttpStatusCode status, MemberSessionState expected)
    {
        // Each case answers once. A retry would reach the endpoint again and fail the test.
        using var endpoint = new ScriptedEndpoint(_ => new HttpResponseMessage(status)
        {
            Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
        });
        using var freshness = CreateChecker(endpoint, "https://identity.test", "test-secret");

        Assert.Equal(expected, await freshness.CheckAsync(Session, CancellationToken.None));
        Assert.Single(endpoint.Bearers);
    }

    [Fact]
    public async Task Should_ReportUnavailableWithoutCheckingTheSession_When_TheTokenRequestFails()
    {
        using var endpoint = new ScriptedEndpoint(tokenStatus: HttpStatusCode.InternalServerError);
        using var freshness = CreateChecker(endpoint, "https://identity.test", "test-secret");

        Assert.Equal(MemberSessionState.Unavailable, await freshness.CheckAsync(Session, CancellationToken.None));
        Assert.Equal(MemberSessionState.Unavailable, await freshness.CheckAsync(Session, CancellationToken.None));

        Assert.Equal(2, endpoint.TokenRequests);
        Assert.Empty(endpoint.Bearers);
    }

    private static HttpMemberSessionFreshness CreateChecker(HttpMessageHandler endpoint, string? authority, string secret,
        TimeProvider? clock = null) =>
        new(new SingleHandlerClientFactory(endpoint),
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Identity:Authority"] = authority,
                ["Identity:ClientSecret"] = secret
            }).Build(),
            clock ?? TimeProvider.System,
            NullLogger<HttpMemberSessionFreshness>.Instance);

    // Answers token requests itself and each session check with the next scripted response, or active by default.
    private sealed class ScriptedEndpoint(
        int expiresIn = 3600,
        HttpStatusCode tokenStatus = HttpStatusCode.OK,
        params Func<HttpRequestMessage, HttpResponseMessage>[] checks) : HttpMessageHandler
    {
        public ScriptedEndpoint(params Func<HttpRequestMessage, HttpResponseMessage>[] checks)
            : this(3600, HttpStatusCode.OK, checks)
        {
        }

        public int TokenRequests { get; private set; }
        public List<string?> Bearers { get; } = [];
        public List<string> CheckUris { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == "/connect/token")
            {
                TokenRequests++;
                return Task.FromResult(new HttpResponseMessage(tokenStatus)
                {
                    Content = JsonContent.Create(new { access_token = $"token-{TokenRequests}", expires_in = expiresIn })
                });
            }

            Bearers.Add(request.Headers.Authorization?.Parameter);
            CheckUris.Add(request.RequestUri.AbsoluteUri);
            if (checks.Length == 0)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { active = true }) });
            Assert.True(Bearers.Count <= checks.Length, "The session check was called more often than scripted.");
            return Task.FromResult(checks[Bearers.Count - 1](request));
        }
    }

    private sealed class SessionEndpoint(HttpStatusCode first, HttpStatusCode second) : HttpMessageHandler
    {
        public int TokenRequests { get; private set; }
        public List<string?> Bearers { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == "/connect/token")
            {
                TokenRequests++;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { access_token = $"token-{TokenRequests}", expires_in = 3600 })
                });
            }

            Assert.Equal("/connect/member-session-check", request.RequestUri.AbsolutePath);
            Bearers.Add(request.Headers.Authorization?.Parameter);
            return Task.FromResult(new HttpResponseMessage(Bearers.Count == 1 ? first : second)
            {
                Content = JsonContent.Create(new { active = true })
            });
        }
    }

    [Fact]
    [Trait("AC", "AC-3")]
    public async Task BudgetExpiringWhileWaitingForTokenRefreshReturnsUnavailableButCallerCancellationStillThrows()
    {
        using var tokenEndpoint = new StalledTokenEndpoint();
        using var freshness = new HttpMemberSessionFreshness(
            new SingleHandlerClientFactory(tokenEndpoint),
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Identity:Authority"] = "https://identity.test",
                ["Identity:ClientSecret"] = "budget-test-secret"
            }).Build(),
            TimeProvider.System,
            NullLogger<HttpMemberSessionFreshness>.Instance);

        // The first check holds the token gate on a fetch that does not observe cancellation.
        Task<MemberSessionState> holder = freshness.CheckAsync(Session, CancellationToken.None);
        await tokenEndpoint.Entered.WaitAsync(TimeSpan.FromSeconds(10));

        // A request that is aborted while queued still propagates the caller's cancellation.
        using (var aborted = new CancellationTokenSource(TimeSpan.FromMilliseconds(100)))
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => freshness.CheckAsync(Session, aborted.Token));

        // A queued request whose own budget runs out reports an outage rather than throwing.
        MemberSessionState queued = await freshness.CheckAsync(Session, CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(MemberSessionState.Unavailable, queued);

        tokenEndpoint.Release();
        Assert.Equal(MemberSessionState.Unavailable, await holder.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    private sealed class StalledTokenEndpoint : HttpMessageHandler
    {
        private readonly TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Entered => entered.Task;

        public void Release() => released.TrySetResult();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            entered.TrySetResult();
            await released.Task;
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        }
    }

    private sealed class SingleHandlerClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
