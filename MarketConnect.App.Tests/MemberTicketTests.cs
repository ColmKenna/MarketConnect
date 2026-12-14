using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Time.Testing;
using System.Security.Claims;

namespace MarketConnect.App.Tests;

[Trait("Story", "US-0056")]
public class MemberTicketTests
{
    [Theory, Trait("AC", "AC-11"), Trait("AC", "AC-12")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NeitherRenewalNorReplayExtendsASession(bool remembered)
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var clock = new FakeTimeProvider();
        var store = new MemberTickets(cache, clock);
        var properties = new AuthenticationProperties
        {
            IsPersistent = remembered, ExpiresUtc = clock.GetUtcNow().AddDays(30)
        };
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(), properties, "Cookies");
        string active = await store.StoreAsync(ticket);
        string revoked = await store.StoreAsync(ticket);
        await store.RemoveAsync(revoked);
        await store.RenewAsync(revoked, ticket);
        Assert.Null(await store.RetrieveAsync(revoked));
        clock.Advance(TimeSpan.FromDays(30) - TimeSpan.FromSeconds(1));
        Assert.NotNull(await store.RetrieveAsync(active));
        await store.RenewAsync(active, ticket);
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(await store.RetrieveAsync(active));
    }
}
