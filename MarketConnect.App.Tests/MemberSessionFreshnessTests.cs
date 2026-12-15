using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace MarketConnect.App.Tests;

[Trait("Story", "US-0057")]
public sealed class MemberSessionFreshnessTests
{
    private static readonly MemberSession Session = new("https://identity.test", "budget-member", Guid.NewGuid().ToString("N"));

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
