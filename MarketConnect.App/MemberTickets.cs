using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Memory;

namespace MarketConnect.App;

public sealed class MemberTickets(IMemoryCache cache, TimeProvider clock) : ITicketStore
{
    public Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        string key = Guid.NewGuid().ToString("N");
        cache.Set(key, ticket, TimeSpan.FromDays(30));
        return Task.FromResult(key);
    }

    public Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        var ticket = cache.Get<AuthenticationTicket>(key);
        if (ticket?.Properties.ExpiresUtc <= clock.GetUtcNow())
        {
            cache.Remove(key);
            ticket = null;
        }
        return Task.FromResult(ticket);
    }

    // Member sessions have a fixed expiry. A concurrent refresh must never restore a removed ticket.
    public Task RenewAsync(string key, AuthenticationTicket ticket) => Task.CompletedTask;

    public Task RemoveAsync(string key)
    {
        cache.Remove(key);
        return Task.CompletedTask;
    }
}
